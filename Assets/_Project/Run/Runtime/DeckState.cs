using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;

namespace Mandato.Run
{
    [Serializable]
    public class DeckState
    {
        public List<string> priorityDrawPile = new List<string>();
        public List<string> drawPile = new List<string>();
        public List<string> discardPile = new List<string>();
        public List<string> removedCardIds = new List<string>();
        public bool allowDiscardReshuffle = false;

        public int TotalActiveCards => priorityDrawPile.Count + drawPile.Count + discardPile.Count;

        public DeckState() { }

        public DeckState(IEnumerable<string> initialCardIds, int seed = 0, IEnumerable<string> priorityCardIds = null)
        {
            Initialize(initialCardIds, seed, priorityCardIds);
        }

        public void Initialize(IEnumerable<string> initialCardIds, int seed = 0, IEnumerable<string> priorityCardIds = null)
        {
            priorityDrawPile.Clear();
            drawPile.Clear();
            discardPile.Clear();
            removedCardIds.Clear();

            if (priorityCardIds != null)
            {
                priorityDrawPile.AddRange(priorityCardIds);
            }

            if (initialCardIds != null)
            {
                drawPile.AddRange(initialCardIds);
            }

            if (seed != 0)
            {
                Shuffle(new Random(seed));
            }
        }

        public void Shuffle(Random rng)
        {
            if (rng == null || drawPile.Count <= 1) return;

            for (int i = drawPile.Count - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                (drawPile[i], drawPile[k]) = (drawPile[k], drawPile[i]);
            }
        }

        public CardDefinition DrawNextCard(
            IReadOnlyDictionary<string, CardDefinition> catalog,
            StatBlock stats,
            int currentMonth,
            Random rng,
            IEnumerable<string> activePerkIds = null,
            PoliticalAxis politicalAxis = null,
            Func<string, int> getNpcRelation = null,
            Func<string, (int step, bool completed, bool failed)> getQuestState = null,
            Func<string, bool> isNpcAvailable = null)
        {
            if (catalog == null)
                return null;

            if (rng == null)
            {
                rng = new Random();
            }

            // 1. Primeiro verifica se há cartas na fila prioritária (ex: Tutorial ou injetadas no topo)
            for (int i = 0; i < priorityDrawPile.Count; i++)
            {
                string priorityId = priorityDrawPile[i];
                if (catalog.TryGetValue(priorityId, out CardDefinition priorityCard) && priorityCard != null)
                {
                    string cardNpc = priorityCard.GetNpcId();
                    bool npcOk = isNpcAvailable == null || string.IsNullOrEmpty(cardNpc) || isNpcAvailable(cardNpc);
                    if (npcOk && priorityCard.AreConditionsMet(stats, currentMonth, activePerkIds, politicalAxis, getNpcRelation, getQuestState))
                    {
                        priorityDrawPile.RemoveAt(i);
                        if (priorityCard.isTutorial)
                        {
                            if (!ContainsCardId(removedCardIds, priorityId))
                            {
                                removedCardIds.Add(priorityId);
                            }
                        }
                        else
                        {
                            discardPile.Add(priorityId);
                        }
                        return priorityCard;
                    }
                }
            }

            if (drawPile.Count == 0 && (!allowDiscardReshuffle || discardPile.Count == 0))
                return null;

            // 2. Se a pilha de compra padrão esvaziar, reembaralha o descarte apenas quando explicitamente permitido
            if (allowDiscardReshuffle && drawPile.Count == 0 && discardPile.Count > 0)
            {
                ReshuffleDiscardIntoDraw(rng);
            }

            CardDefinition drawn = TryDrawEligibleCard(catalog, stats, currentMonth, rng, activePerkIds, politicalAxis, getNpcRelation, getQuestState, isNpcAvailable);
            if (drawn != null)
            {
                return drawn;
            }

            // Se não encontrou na pilha de compra mas há descarte, tenta reembaralhar o descarte apenas quando permitido
            if (allowDiscardReshuffle && discardPile.Count > 0)
            {
                ReshuffleDiscardIntoDraw(rng);
                return TryDrawEligibleCard(catalog, stats, currentMonth, rng, activePerkIds, politicalAxis, getNpcRelation, getQuestState, isNpcAvailable);
            }

            return null;
        }

        private CardDefinition TryDrawEligibleCard(
            IReadOnlyDictionary<string, CardDefinition> catalog,
            StatBlock stats,
            int currentMonth,
            Random rng,
            IEnumerable<string> activePerkIds,
            PoliticalAxis politicalAxis,
            Func<string, int> getNpcRelation,
            Func<string, (int step, bool completed, bool failed)> getQuestState,
            Func<string, bool> isNpcAvailable)
        {
            if (drawPile.Count == 0) return null;

            var eligibleIndices = new List<int>();
            var eligibleWeights = new List<int>();
            int totalWeight = 0;

            for (int i = 0; i < drawPile.Count; i++)
            {
                string cardId = drawPile[i];
                if (catalog.TryGetValue(cardId, out CardDefinition card) && card != null)
                {
                    string cardNpc = card.GetNpcId();
                    bool npcOk = isNpcAvailable == null || string.IsNullOrEmpty(cardNpc) || isNpcAvailable(cardNpc);
                    if (npcOk && card.AreConditionsMet(stats, currentMonth, activePerkIds, politicalAxis, getNpcRelation, getQuestState))
                    {
                        eligibleIndices.Add(i);
                        int weight = Math.Max(1, card.baseWeight);
                        eligibleWeights.Add(weight);
                        totalWeight += weight;
                    }
                }
            }

            if (eligibleIndices.Count == 0 || totalWeight <= 0)
            {
                return null;
            }

            // Sorteio ponderado pelo peso base da carta
            int roll = rng.Next(totalWeight);
            int accumulated = 0;
            int chosenEligibleIndex = 0;

            for (int k = 0; k < eligibleWeights.Count; k++)
            {
                accumulated += eligibleWeights[k];
                if (roll < accumulated)
                {
                    chosenEligibleIndex = k;
                    break;
                }
            }

            int drawIndex = eligibleIndices[chosenEligibleIndex];
            string chosenId = drawPile[drawIndex];
            drawPile.RemoveAt(drawIndex);
            discardPile.Add(chosenId);
            return catalog[chosenId];
        }

        public void InjectCard(string cardId, bool onTop = false, bool forceRestore = false)
        {
            if (string.IsNullOrEmpty(cardId)) return;

            if (ContainsCardId(removedCardIds, cardId))
            {
                if (!forceRestore)
                {
                    return;
                }
                removedCardIds.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            }

            if (ContainsCardId(priorityDrawPile, cardId) || ContainsCardId(drawPile, cardId))
            {
                return;
            }

            if (ContainsCardId(discardPile, cardId))
            {
                if (!forceRestore)
                {
                    return;
                }
                discardPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            }

            if (onTop)
            {
                priorityDrawPile.Insert(0, cardId);
            }
            else
            {
                drawPile.Add(cardId);
            }
        }

        public bool MoveToPriorityTop(string cardId, bool forceRestore = true)
        {
            if (string.IsNullOrEmpty(cardId)) return false;

            if (ContainsCardId(removedCardIds, cardId))
            {
                if (!forceRestore)
                {
                    return false;
                }
                removedCardIds.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            }

            priorityDrawPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            drawPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            discardPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));

            priorityDrawPile.Insert(0, cardId);
            return true;
        }

        private static bool ContainsCardId(List<string> pile, string cardId)
        {
            if (pile == null || string.IsNullOrEmpty(cardId)) return false;

            for (int i = 0; i < pile.Count; i++)
            {
                if (string.Equals(pile[i], cardId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public void RemoveCard(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return;

            priorityDrawPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            drawPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));
            discardPile.RemoveAll(id => string.Equals(id, cardId, StringComparison.OrdinalIgnoreCase));

            if (!removedCardIds.Contains(cardId))
            {
                removedCardIds.Add(cardId);
            }
        }

        public List<string> RemoveCardsByNpc(string npcId, IReadOnlyDictionary<string, CardDefinition> catalog)
        {
            if (string.IsNullOrEmpty(npcId) || catalog == null) return new List<string>();

            var toRemove = new List<string>();

            foreach (var cardId in drawPile)
            {
                if (catalog.TryGetValue(cardId, out CardDefinition card) && card != null)
                {
                    if (string.Equals(card.GetNpcId(), npcId, StringComparison.OrdinalIgnoreCase) && !toRemove.Contains(cardId))
                    {
                        toRemove.Add(cardId);
                    }
                }
            }

            foreach (var cardId in priorityDrawPile)
            {
                if (catalog.TryGetValue(cardId, out CardDefinition card) && card != null)
                {
                    if (string.Equals(card.GetNpcId(), npcId, StringComparison.OrdinalIgnoreCase) && !toRemove.Contains(cardId))
                    {
                        toRemove.Add(cardId);
                    }
                }
            }

            foreach (var cardId in discardPile)
            {
                if (catalog.TryGetValue(cardId, out CardDefinition card) && card != null)
                {
                    if (string.Equals(card.GetNpcId(), npcId, StringComparison.OrdinalIgnoreCase) && !toRemove.Contains(cardId))
                    {
                        toRemove.Add(cardId);
                    }
                }
            }

            foreach (var cardId in toRemove)
            {
                RemoveCard(cardId);
            }

            return toRemove;
        }

        public void ReshuffleDiscardIntoDraw(Random rng)
        {
            if (discardPile.Count == 0) return;

            drawPile.AddRange(discardPile);
            discardPile.Clear();
            Shuffle(rng);
        }
    }
}
