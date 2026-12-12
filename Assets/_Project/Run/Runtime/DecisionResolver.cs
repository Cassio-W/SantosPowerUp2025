using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;

namespace Mandato.Run
{
    [Serializable]
    public struct DecisionRecord
    {
        public string cardId;
        public int choiceIndex;
        public string choiceLabel;
        public int monthIndex;
        public string displayDate;

        public DecisionRecord(string cardId, int choiceIndex, string choiceLabel, int monthIndex, string displayDate)
        {
            this.cardId = cardId ?? string.Empty;
            this.choiceIndex = choiceIndex;
            this.choiceLabel = choiceLabel ?? string.Empty;
            this.monthIndex = monthIndex;
            this.displayDate = displayDate ?? string.Empty;
        }
    }

    [Serializable]
    public class ResolutionReport
    {
        public string cardId = string.Empty;
        public string cardTitle = string.Empty;
        public int choiceIndex = 0;
        public string choiceLabel = string.Empty;

        public StatBlock statsBefore;
        public StatBlock statsAfter;
        public StatBlock impactsApplied;

        public int deltaPoliticalX = 0;
        public int deltaPoliticalY = 0;
        public int npcPoliticalDeltaX = 0;
        public int npcPoliticalDeltaY = 0;

        public List<string> injectedCardIds = new List<string>();
        public List<string> removedCardIds = new List<string>();
        public string grantedPerkId = string.Empty;
        public string presentationCue = string.Empty;

        // Narrativa & NPCs
        public string npcId = string.Empty;
        public int npcRelationBefore = 0;
        public int npcRelationAfter = 0;
        public int npcRelationDelta = 0;

        // Quests
        public List<string> advancedQuestIds = new List<string>();
        public List<string> completedQuestIds = new List<string>();
        public List<string> failedQuestIds = new List<string>();
        public List<string> grantedRewardPerkIds = new List<string>();
        public List<string> grantedRewardActionIds = new List<string>();
        public List<string> rescuedByPerkIds = new List<string>();

        public RunTermination resultingTermination;

        /// <summary>ID do investimento iniciado por esta decisão. Vazio se nenhum.</summary>
        public string startedInvestmentId = string.Empty;

        /// <summary>Nível da guerra declarada por esta decisão. None se nenhuma.</summary>
        public WarLevel startedWarLevel = WarLevel.None;

        /// <summary>Se verdadeiro, o perk "Sempre Aposte em Nada" anulou as mudanças desta proposta.</summary>
        public bool impactsIgnoredByPerk = false;

        public bool IsRunTerminated => resultingTermination.IsDefeat || resultingTermination.IsVictory;
    }

    public static class DecisionResolver
    {
        public const int DefaultAcceptNpcRelationDelta = 5;
        public const int DefaultRejectNpcRelationDelta = -5;
        public const int DefaultProposalPoliticalStep = PoliticalAxis.DefaultProposalStep;
        public const int DefaultRelationPoliticalStep = PoliticalAxis.DefaultRelationStep;

        public static float GetIgnoreProposalImpactsChance(RunState runState, IReadOnlyDictionary<string, PerkDefinition> perkCatalog = null)
        {
            if (runState == null || runState.activePerkIds == null) return 0f;

            float maxChance = 0f;
            foreach (var perkId in runState.activePerkIds)
            {
                if (string.IsNullOrEmpty(perkId)) continue;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkId, out var def) && def != null && def.ignoreProposalImpactsChance > 0f)
                {
                    if (def.ignoreProposalImpactsChance > maxChance)
                        maxChance = def.ignoreProposalImpactsChance;
                }
                else if (string.Equals(perkId, "SempreAposteEmNada", StringComparison.OrdinalIgnoreCase))
                {
                    if (0.10f > maxChance)
                        maxChance = 0.10f;
                }
            }
            return maxChance;
        }

        private static float GetResponseEconomyLossReduction(RunState runState, IReadOnlyDictionary<string, PerkDefinition> perkCatalog)
        {
            if (runState == null || runState.activePerkIds == null) return 0f;
            float maxReduction = 0f;
            foreach (var perkId in runState.activePerkIds)
            {
                if (string.IsNullOrEmpty(perkId)) continue;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkId, out var def) && def != null && def.responseEconomyLossReduction > 0f)
                {
                    if (def.responseEconomyLossReduction > maxReduction) maxReduction = def.responseEconomyLossReduction;
                }
                else if (string.Equals(perkId, "TesouraDeOuro", StringComparison.OrdinalIgnoreCase))
                {
                    if (0.25f > maxReduction) maxReduction = 0.25f;
                }
            }
            return UnityEngine.Mathf.Clamp01(maxReduction);
        }

        private static int GetEconomyBonusOnCorruptionGain(RunState runState, IReadOnlyDictionary<string, PerkDefinition> perkCatalog)
        {
            if (runState == null || runState.activePerkIds == null) return 0;
            int totalBonus = 0;
            foreach (var perkId in runState.activePerkIds)
            {
                if (string.IsNullOrEmpty(perkId)) continue;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkId, out var def) && def != null && def.economyBonusOnCorruptionGain > 0)
                {
                    totalBonus += def.economyBonusOnCorruptionGain;
                }
                else if (string.Equals(perkId, "ACasaSempreGanha", StringComparison.OrdinalIgnoreCase))
                {
                    totalBonus += 5;
                }
            }
            return totalBonus;
        }

        private static float GetForeignLeaderRelationsLossReduction(RunState runState, IReadOnlyDictionary<string, PerkDefinition> perkCatalog)
        {
            if (runState == null || runState.activePerkIds == null) return 0f;
            float maxReduction = 0f;
            foreach (var perkId in runState.activePerkIds)
            {
                if (string.IsNullOrEmpty(perkId)) continue;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkId, out var def) && def != null && def.foreignLeaderRelationsLossReduction > 0f)
                {
                    if (def.foreignLeaderRelationsLossReduction > maxReduction) maxReduction = def.foreignLeaderRelationsLossReduction;
                }
                else if (string.Equals(perkId, "OBrasilNaoSeCurvou", StringComparison.OrdinalIgnoreCase))
                {
                    if (0.30f > maxReduction) maxReduction = 0.30f;
                }
            }
            return UnityEngine.Mathf.Clamp01(maxReduction);
        }

        public static ResolutionReport Resolve(
            RunState runState,
            DeckState deckState,
            CardDefinition card,
            int choiceIndex,
            IReadOnlyDictionary<string, QuestDefinition> questCatalog = null,
            IReadOnlyDictionary<string, PerkDefinition> perkCatalog = null,
            IReadOnlyDictionary<string, NpcDefinition> npcCatalog = null,
            float? customIgnoreRoll = null)
        {
            if (runState == null || card == null) return null;
            if (choiceIndex < 0 || choiceIndex > 1) return null;

            ChoiceDefinition choice = card.GetChoice(choiceIndex);
            if (choice == null) return null;

            string resolvedNpcId = card.GetNpcId();

            var report = new ResolutionReport
            {
                cardId = card.id,
                cardTitle = card.title,
                choiceIndex = choiceIndex,
                choiceLabel = choice.label,
                statsBefore = runState.stats.Clone(),
                deltaPoliticalX = choice.deltaPoliticalX,
                deltaPoliticalY = choice.deltaPoliticalY,
                grantedPerkId = choice.GetGrantPerkId(),
                presentationCue = choice.presentationCue,
                npcId = resolvedNpcId
            };

            // Verifica o perk "Sempre Aposte em Nada" (10% de chance de não acontecer mudança alguma)
            float ignoreChance = GetIgnoreProposalImpactsChance(runState, perkCatalog);
            bool ignoreImpacts = false;
            if (ignoreChance > 0f)
            {
                float roll;
                if (customIgnoreRoll.HasValue)
                {
                    roll = customIgnoreRoll.Value;
                }
                else
                {
                    int hashSeed = (runState.seed != 0 ? runState.seed : Environment.TickCount)
                                   ^ (runState.calendar.currentMonthIndex * 7919)
                                   ^ ((runState.decisionHistory?.Count ?? 0) * 104729);
                    roll = (float)new Random(hashSeed).NextDouble();
                }

                if (roll < ignoreChance)
                {
                    ignoreImpacts = true;
                    report.impactsIgnoredByPerk = true;
                }
            }

            NpcDefinition resolvedNpc = card.npc;
            if (resolvedNpc == null && !string.IsNullOrEmpty(resolvedNpcId) && npcCatalog != null)
            {
                npcCatalog.TryGetValue(resolvedNpcId, out resolvedNpc);
            }

            // Salva snapshot pré-decisão para consumível Deepfake de Emergência
            runState.lastDecisionStatsBefore = runState.stats.Clone();
            runState.hasLastDecisionStats = true;

            if (ignoreImpacts)
            {
                report.statsAfter = runState.stats.Clone();
                report.impactsApplied = new StatBlock(0, 0, 0, 0, 0);
                report.deltaPoliticalX = 0;
                report.deltaPoliticalY = 0;
                report.npcPoliticalDeltaX = 0;
                report.npcPoliticalDeltaY = 0;
            }
            else
            {
                // 1. Aplica impactos em atributos (com modificadores de perks e consumíveis ativos)
                StatBlock effectiveImpacts = choice.statImpacts?.Clone() ?? new StatBlock(0, 0, 0, 0, 0);

                if (runState.preventCorruptionChangeThisMonth)
                {
                    effectiveImpacts.corruption = 0;
                }

                if (effectiveImpacts.economy < 0)
                {
                    float econLossReduction = GetResponseEconomyLossReduction(runState, perkCatalog);
                    if (econLossReduction > 0f)
                    {
                        effectiveImpacts.economy = UnityEngine.Mathf.RoundToInt(effectiveImpacts.economy * (1f - econLossReduction));
                    }
                }

                if (effectiveImpacts.corruption > 0)
                {
                    int corruptionEconBonus = GetEconomyBonusOnCorruptionGain(runState, perkCatalog);
                    if (corruptionEconBonus > 0)
                    {
                        effectiveImpacts.economy += corruptionEconBonus;
                    }
                }

                if (resolvedNpc != null && resolvedNpc.isForeignLeader && effectiveImpacts.internationalRelations < 0)
                {
                    float relLossReduction = GetForeignLeaderRelationsLossReduction(runState, perkCatalog);
                    if (relLossReduction > 0f)
                    {
                        effectiveImpacts.internationalRelations = UnityEngine.Mathf.RoundToInt(effectiveImpacts.internationalRelations * (1f - relLossReduction));
                    }
                }

                runState.ApplyStatImpacts(effectiveImpacts, choice.hasCorruptionMods, perkCatalog);
                report.statsAfter = runState.stats.Clone();
                report.impactsApplied = effectiveImpacts.Clone();

                // 2. Aplica deslocamento do eixo político da escolha
                if (choice.deltaPoliticalX != 0 || choice.deltaPoliticalY != 0)
                {
                    runState.ApplyPoliticalDelta(choice.deltaPoliticalX, choice.deltaPoliticalY);
                }

                // Deslocamento na direção do eixo político do NPC (ao aceitar proposta)
                int npcPolDeltaX = 0;
                int npcPolDeltaY = 0;
                if (choiceIndex == 0) // Apenas aceitar proposta desloca em direção ao viés do NPC
                {
                    if (resolvedNpc != null)
                    {
                        var (pDx, pDy) = runState.MovePoliticalAxisTowards(
                            resolvedNpc.politicalBiasX,
                            resolvedNpc.politicalBiasY,
                            DefaultProposalPoliticalStep
                        );
                        npcPolDeltaX = pDx;
                        npcPolDeltaY = pDy;
                    }
                }

                report.deltaPoliticalX = choice.deltaPoliticalX + npcPolDeltaX;
                report.deltaPoliticalY = choice.deltaPoliticalY + npcPolDeltaY;
                report.npcPoliticalDeltaX = npcPolDeltaX;
                report.npcPoliticalDeltaY = npcPolDeltaY;
            }

            // 3. Atualiza o baralho (injeção e remoção)
            if (deckState != null)
            {
                foreach (string id in choice.GetInjectCardIds())
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        deckState.InjectCard(id, onTop: false);
                        report.injectedCardIds.Add(id);
                    }
                }

                foreach (string id in choice.GetRemoveCardIds())
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        deckState.RemoveCard(id);
                        report.removedCardIds.Add(id);
                    }
                }
            }

            // 4. Concede perk se houver
            string perkToGrant = choice.GetGrantPerkId();
            if (!string.IsNullOrEmpty(perkToGrant))
            {
                int duration = 0;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkToGrant, out var perkDef) && perkDef != null)
                {
                    duration = perkDef.durationMonths;
                }
                runState.GrantPerk(perkToGrant, duration, perkCatalog);
            }

            // 5. Agenda evento interativo se a escolha definir um
            if (!string.IsNullOrEmpty(choice.scheduleEventId))
            {
                runState.ScheduleEvent(choice.scheduleEventId);
            }

            // 5b. Inicia Investimento a Longo Prazo se a escolha definir um
            string investmentIdToStart = choice.GetStartInvestmentId();
            if (!string.IsNullOrEmpty(investmentIdToStart))
            {
                int duration = choice.startInvestment != null
                    ? choice.startInvestment.durationMonths
                    : 12; // fallback genérico se só ID foi configurado
                runState.StartInvestment(investmentIdToStart, duration);
                report.startedInvestmentId = investmentIdToStart;
            }

            // 5c. Agenda a declaração de guerra se a escolha for uma resolução diplomática extremamente hostil.
            // A guerra é deflagrada de fato quando o NPC sai da sala e o mês vira (MonthlyEffectsResolver).
            if (choice.triggersWar != WarLevel.None && (runState.war == null || !runState.war.HasStarted))
            {
                runState.pendingWarLevel = choice.triggersWar;
                runState.pendingWarTargetId = choice.warTargetId ?? string.Empty;
                report.startedWarLevel = choice.triggersWar;
            }

            // 6. Atualização de Relação com NPC
            if (!string.IsNullOrEmpty(resolvedNpcId))
            {
                var npcState = runState.GetOrCreateNpcState(resolvedNpcId);
                report.npcRelationBefore = npcState.relationScore;
                npcState.RecordInteraction();

                int relationDelta = choice.deltaNpcRelation != 0
                    ? choice.deltaNpcRelation
                    : (choiceIndex == 0 ? DefaultAcceptNpcRelationDelta : DefaultRejectNpcRelationDelta);

                npcState.ModifyRelation(relationDelta);
                report.npcRelationAfter = npcState.relationScore;
                report.npcRelationDelta = relationDelta;
            }

            // 6. Resolução de Quests
            if (questCatalog != null)
            {
                foreach (var kvp in questCatalog)
                {
                    string qId = kvp.Key;
                    QuestDefinition qDef = kvp.Value;
                    if (qDef == null || qDef.steps == null || qDef.steps.Count == 0) continue;

                    var qState = runState.GetOrCreateQuestState(qId);
                    if (qState.isCompleted || qState.isFailed) continue;

                    if (qState.currentStepIndex < qDef.steps.Count)
                    {
                        var step = qDef.steps[qState.currentStepIndex];
                        if (step != null && string.Equals(step.GetTriggerCardId(), card.id, StringComparison.OrdinalIgnoreCase))
                        {
                            if (step.requiredChoiceIndex == -1 || step.requiredChoiceIndex == choiceIndex)
                            {
                                bool advanced = qState.AdvanceStep(qDef);
                                if (advanced)
                                {
                                    report.advancedQuestIds.Add(qId);
                                    if (qState.isCompleted)
                                    {
                                        report.completedQuestIds.Add(qId);
                                        string rewardPerk = qDef.GetRewardPerkId();
                                        if (!string.IsNullOrEmpty(rewardPerk))
                                        {
                                            int rewardDuration = 0;
                                            if (perkCatalog != null && perkCatalog.TryGetValue(rewardPerk, out var rewardDef) && rewardDef != null)
                                            {
                                                rewardDuration = rewardDef.durationMonths;
                                            }
                                            runState.GrantPerk(rewardPerk, rewardDuration, perkCatalog);
                                            report.grantedRewardPerkIds.Add(rewardPerk);
                                        }

                                        string rewardAction = qDef.GetRewardActionId();
                                        if (!string.IsNullOrEmpty(rewardAction))
                                        {
                                            runState.UnlockAction(rewardAction);
                                            report.grantedRewardActionIds.Add(rewardAction);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                qState.FailQuest();
                                report.failedQuestIds.Add(qId);
                            }
                        }
                    }
                }
            }

            // 7. Registra no histórico da run
            var record = new DecisionRecord(
                card.id,
                choiceIndex,
                choice.label,
                runState.calendar.currentMonthIndex,
                runState.calendar.DisplayDate
            );
            runState.decisionHistory.Add(record.cardId);

            // Registra os detalhes completos da decisão para a UI diegética do calendário
            string resolvedNpcName = resolvedNpcId;
            if (card.npc != null && !string.IsNullOrEmpty(card.npc.displayName))
            {
                resolvedNpcName = card.npc.displayName;
            }
            else if (!string.IsNullOrEmpty(resolvedNpcId) && npcCatalog != null && npcCatalog.TryGetValue(resolvedNpcId, out var nDef) && nDef != null && !string.IsNullOrEmpty(nDef.displayName))
            {
                resolvedNpcName = nDef.displayName;
            }
            else if (string.IsNullOrEmpty(resolvedNpcName))
            {
                resolvedNpcName = "Ministério";
            }

            string stat1Txt = string.Empty;
            bool stat1Pos = true;
            string stat2Txt = string.Empty;
            bool stat2Pos = true;

            if (choice.statImpacts != null)
            {
                var impacts = new List<(string text, bool positive)>();
                if (choice.statImpacts.popularApproval != 0)
                    impacts.Add(($"{choice.statImpacts.popularApproval:+0;-0} Popularidade", choice.statImpacts.popularApproval > 0));
                if (choice.statImpacts.economy != 0)
                    impacts.Add(($"{choice.statImpacts.economy:+0;-0} Economia", choice.statImpacts.economy > 0));
                if (choice.statImpacts.internationalRelations != 0)
                    impacts.Add(($"{choice.statImpacts.internationalRelations:+0;-0} Relações", choice.statImpacts.internationalRelations > 0));
                if (choice.statImpacts.climaticChanges != 0)
                    impacts.Add(($"{choice.statImpacts.climaticChanges:+0;-0} Clima", choice.statImpacts.climaticChanges > 0));
                if (choice.statImpacts.corruption != 0)
                    impacts.Add(($"{choice.statImpacts.corruption:+0;-0} Corrupção", choice.statImpacts.corruption < 0));

                if (impacts.Count > 0)
                {
                    stat1Txt = impacts[0].text;
                    stat1Pos = impacts[0].positive;
                }
                if (impacts.Count > 1)
                {
                    stat2Txt = impacts[1].text;
                    stat2Pos = impacts[1].positive;
                }
            }

            string perkSum = string.Empty;
            if (!string.IsNullOrEmpty(perkToGrant))
            {
                perkSum = $"★ Perk: {perkToGrant}";
            }

            var monthRecord = new MonthDecisionRecord
            {
                monthIndex = runState.calendar.currentMonthIndex,
                cardId = card.id,
                title = card.title,
                npcName = resolvedNpcName,
                isApproved = (choiceIndex == 0),
                choiceLabel = choice.label,
                stat1Text = stat1Txt,
                stat1Positive = stat1Pos,
                stat2Text = stat2Txt,
                stat2Positive = stat2Pos,
                perkText = perkSum,
                isEvent = false
            };
            runState.RecordMonthDecision(monthRecord);

            // 8. Avalia e aplica perks de resgate emergencial caso algum atributo tenha zerado
            var rescued = runState.CheckAndApplyEmergencyRescue(perkCatalog);
            if (rescued != null && rescued.Count > 0)
            {
                report.rescuedByPerkIds.AddRange(rescued);
                report.statsAfter = runState.stats.Clone();
            }

            // 9. Atualiza o status terminal
            runState.UpdateTermination();
            report.resultingTermination = runState.termination;

            return report;
        }
    }
}
