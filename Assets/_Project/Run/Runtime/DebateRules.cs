using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;

namespace Mandato.Run
{
    public enum DebateDuelOutcome
    {
        Tie = 0,
        PlayerWin = 1,
        RivalWin = 2
    }

    /// <summary>
    /// Distribuição real (em %, somando exatamente 100) da próxima jogada do rival no Debate.
    /// A mesma distribuição é usada tanto para o sorteio quanto para a revelação tática na UI.
    /// </summary>
    [Serializable]
    public struct DebateActionProbabilities
    {
        public int attackPercent;
        public int defendPercent;
        public int manipulatePercent;

        public DebateActionProbabilities(int attack, int defend, int manipulate)
        {
            attackPercent = attack;
            defendPercent = defend;
            manipulatePercent = manipulate;
        }

        public int Total => attackPercent + defendPercent + manipulatePercent;

        public int Get(DebateAction action)
        {
            return action switch
            {
                DebateAction.Attack => attackPercent,
                DebateAction.Defend => defendPercent,
                DebateAction.Manipulate => manipulatePercent,
                _ => 0
            };
        }

        public DebateAction MostLikelyAction()
        {
            if (attackPercent >= defendPercent && attackPercent >= manipulatePercent)
                return DebateAction.Attack;
            if (defendPercent >= manipulatePercent)
                return DebateAction.Defend;
            return DebateAction.Manipulate;
        }
    }

    /// <summary>
    /// Projeção das probabilidades reais filtrada conforme o Relacionamento com o rival.
    /// </summary>
    [Serializable]
    public class RevealedProbabilities
    {
        public DebateRevealLevel revealLevel;
        public bool hasTopAction;
        public DebateAction topAction;
        public bool hasPercentages;
        public bool isRounded;
        public int attackPercent;
        public int defendPercent;
        public int manipulatePercent;

        public int GetDisplayedPercent(DebateAction action)
        {
            return action switch
            {
                DebateAction.Attack => attackPercent,
                DebateAction.Defend => defendPercent,
                DebateAction.Manipulate => manipulatePercent,
                _ => 0
            };
        }

        public string FormatForAction(DebateAction action)
        {
            switch (revealLevel)
            {
                case DebateRevealLevel.Hidden:
                    return "???";
                case DebateRevealLevel.TopActionOnly:
                    return (hasTopAction && topAction == action) ? "PROVÁVEL" : "---";
                case DebateRevealLevel.RoundedPercentages:
                    return $"~{GetDisplayedPercent(action)}%";
                case DebateRevealLevel.ExactPercentages:
                    return $"{GetDisplayedPercent(action)}%";
                default:
                    return "???";
            }
        }
    }

    /// <summary>Relatório de um duelo individual dentro de uma MD3 do Debate.</summary>
    [Serializable]
    public class DebateDuelReport
    {
        public int md3Index;
        public int duelIndex;
        public DebateAction playerAction;
        public DebateAction rivalAction;
        public DebateDuelOutcome duelOutcome;
        public int playerScoreInMd3;
        public int rivalScoreInMd3;
        public bool md3JustFinished;
        public bool md3PlayerWon;
        public bool md3TimedOutByTieLimit;
        public bool sessionFinished;
        public DebateActionProbabilities probabilitiesUsed;
    }

    /// <summary>
    /// Sessão pura do minigame de Debate Presidencial (5 rodadas independentes de MD3).
    /// 100% testável sem Unity/cenas.
    /// </summary>
    public class DebateSession
    {
        public const int PointsToWinMd3 = 2;

        public int TotalMd3Count { get; }
        public int MaxDuelsPerMd3 { get; }
        public int DebateMonthIndex { get; }
        public int Seed { get; }
        public DebateRivalConfig Rival { get; }
        public int RivalRelation { get; }
        public IReadOnlyList<DebateRevealTier> RevealTiers { get; }

        public int CurrentMd3Index { get; private set; }
        public int CurrentDuelIndex { get; private set; }
        public int PlayerScoreInCurrentMd3 { get; private set; }
        public int RivalScoreInCurrentMd3 { get; private set; }
        public int TotalPlayerDuelWins { get; private set; }
        public int TotalRivalDuelWins { get; private set; }
        public bool IsFinished { get; private set; }

        private readonly bool[] md3Results;
        private readonly bool[] md3Completed;
        private readonly List<DebateAction> playerHistory = new List<DebateAction>();

        public bool[] GetMd3ResultsCopy() => (bool[])md3Results.Clone();
        public bool[] GetMd3CompletedCopy() => (bool[])md3Completed.Clone();
        public IReadOnlyList<DebateAction> PlayerHistory => playerHistory;

        public int Md3WinsCount
        {
            get
            {
                int wins = 0;
                for (int i = 0; i < md3Results.Length; i++)
                {
                    if (md3Completed[i] && md3Results[i]) wins++;
                }
                return wins;
            }
        }

        public int Md3LossesCount
        {
            get
            {
                int losses = 0;
                for (int i = 0; i < md3Results.Length; i++)
                {
                    if (md3Completed[i] && !md3Results[i]) losses++;
                }
                return losses;
            }
        }

        public DebateSession(
            DebateRivalConfig rival,
            int rivalRelation,
            int seed,
            int md3Count = 5,
            int maxDuelsPerMd3 = 7,
            int debateMonthIndex = 42,
            IReadOnlyList<DebateRevealTier> revealTiers = null)
        {
            Rival = rival ?? ElectionBalance.CreateDefault().rivals[0];
            RivalRelation = rivalRelation;
            Seed = seed;
            TotalMd3Count = Math.Max(1, md3Count);
            MaxDuelsPerMd3 = Math.Max(3, maxDuelsPerMd3);
            DebateMonthIndex = debateMonthIndex;
            RevealTiers = revealTiers ?? ElectionBalance.CreateDefault().revealTiers;

            md3Results = new bool[TotalMd3Count];
            md3Completed = new bool[TotalMd3Count];
            CurrentMd3Index = 0;
            CurrentDuelIndex = 0;
            PlayerScoreInCurrentMd3 = 0;
            RivalScoreInCurrentMd3 = 0;
            TotalPlayerDuelWins = 0;
            TotalRivalDuelWins = 0;
            IsFinished = false;
        }

        public static DebateSession CreateFromRun(RunState run)
        {
            var balance = ElectionRules.BalanceOf(run);
            string rivalId = run?.election?.rivalNpcId ?? string.Empty;
            var rival = balance.FindRival(rivalId);
            int relation = run != null ? run.GetNpcRelation(rivalId) : 0;
            int seed = run != null ? run.seed : 0;

            return new DebateSession(
                rival: rival,
                rivalRelation: relation,
                seed: seed,
                md3Count: balance.md3Count,
                maxDuelsPerMd3: balance.maxDuelsPerMd3,
                debateMonthIndex: balance.debateMonthIndex,
                revealTiers: balance.revealTiers
            );
        }

        /// <summary>Probabilidades matemáticas reais da próxima jogada do rival.</summary>
        public DebateActionProbabilities GetNextRivalProbabilities()
        {
            return DebateRules.ComputeProbabilities(Rival, playerHistory);
        }

        /// <summary>Probabilidades filtradas pelo Relacionamento com o rival para exibição na UI.</summary>
        public RevealedProbabilities GetRevealedProbabilities()
        {
            return DebateRules.BuildRevealedProbabilities(GetNextRivalProbabilities(), RivalRelation, RevealTiers);
        }

        /// <summary>
        /// Submete a ação do jogador para o duelo atual.
        /// Usa as mesmas probabilidades matemáticas exibidas (filtradas) para sortear a ação do rival.
        /// </summary>
        public DebateDuelReport SubmitPlayerAction(DebateAction playerAction)
        {
            if (IsFinished) return null;

            int md3Idx = CurrentMd3Index;
            int duelIdx = CurrentDuelIndex;

            var probs = GetNextRivalProbabilities();
            var rng = CreateDuelRng(md3Idx, duelIdx);
            var rivalAction = DebateRules.SampleAction(probs, rng);
            var outcome = DebateRules.ResolveDuel(playerAction, rivalAction);

            playerHistory.Add(playerAction);

            if (outcome == DebateDuelOutcome.PlayerWin)
            {
                PlayerScoreInCurrentMd3++;
                TotalPlayerDuelWins++;
            }
            else if (outcome == DebateDuelOutcome.RivalWin)
            {
                RivalScoreInCurrentMd3++;
                TotalRivalDuelWins++;
            }

            CurrentDuelIndex++;

            bool md3Finished = false;
            bool md3PlayerWon = false;
            bool timedOut = false;

            if (PlayerScoreInCurrentMd3 >= PointsToWinMd3)
            {
                md3Finished = true;
                md3PlayerWon = true;
            }
            else if (RivalScoreInCurrentMd3 >= PointsToWinMd3)
            {
                md3Finished = true;
                md3PlayerWon = false;
            }
            else if (CurrentDuelIndex >= MaxDuelsPerMd3)
            {
                // Teto de duelos por empates repetidos: MD3 conta como perdida
                md3Finished = true;
                md3PlayerWon = false;
                timedOut = true;
            }

            int reportedPlayerScore = PlayerScoreInCurrentMd3;
            int reportedRivalScore = RivalScoreInCurrentMd3;

            if (md3Finished)
            {
                md3Results[md3Idx] = md3PlayerWon;
                md3Completed[md3Idx] = true;
                CurrentMd3Index++;
                CurrentDuelIndex = 0;
                PlayerScoreInCurrentMd3 = 0;
                RivalScoreInCurrentMd3 = 0;

                if (CurrentMd3Index >= TotalMd3Count)
                {
                    IsFinished = true;
                }
            }

            return new DebateDuelReport
            {
                md3Index = md3Idx,
                duelIndex = duelIdx,
                playerAction = playerAction,
                rivalAction = rivalAction,
                duelOutcome = outcome,
                playerScoreInMd3 = reportedPlayerScore,
                rivalScoreInMd3 = reportedRivalScore,
                md3JustFinished = md3Finished,
                md3PlayerWon = md3PlayerWon,
                md3TimedOutByTieLimit = timedOut,
                sessionFinished = IsFinished,
                probabilitiesUsed = probs
            };
        }

        private Random CreateDuelRng(int md3Idx, int duelIdx)
        {
            int mixed = unchecked(
                (Seed != 0 ? Seed : 1337)
                ^ (DebateMonthIndex * 7919)
                ^ ((md3Idx + 1) * 104729)
                ^ ((duelIdx + 1) * 31337)
            );
            return new Random(mixed);
        }
    }

    /// <summary>
    /// Regras puras do Pedra-Papel-Tesoura do Debate, IA adaptativa e filtragem de probabilidades por Relacionamento.
    /// </summary>
    public static class DebateRules
    {
        /// <summary>
        /// Tabela clássica: Atacar vence Manipular; Manipular vence Defender; Defender vence Atacar.
        /// Ações iguais resultam em empate (não pontuam).
        /// </summary>
        public static DebateDuelOutcome ResolveDuel(DebateAction player, DebateAction rival)
        {
            if (player == rival) return DebateDuelOutcome.Tie;

            bool playerWins =
                (player == DebateAction.Attack && rival == DebateAction.Manipulate) ||
                (player == DebateAction.Manipulate && rival == DebateAction.Defend) ||
                (player == DebateAction.Defend && rival == DebateAction.Attack);

            return playerWins ? DebateDuelOutcome.PlayerWin : DebateDuelOutcome.RivalWin;
        }

        /// <summary>Retorna a ação que derrota <paramref name="action"/>.</summary>
        public static DebateAction GetCounterTo(DebateAction action)
        {
            return action switch
            {
                DebateAction.Attack => DebateAction.Defend,
                DebateAction.Defend => DebateAction.Manipulate,
                DebateAction.Manipulate => DebateAction.Attack,
                _ => DebateAction.Defend
            };
        }

        /// <summary>
        /// Calcula as probabilidades matemáticas da próxima jogada do rival (soma sempre = 100%).
        /// Combina pesos base do rival com adaptação à ação mais frequente do jogador no histórico recente.
        /// </summary>
        public static DebateActionProbabilities ComputeProbabilities(
            DebateRivalConfig rival,
            IReadOnlyList<DebateAction> playerHistory)
        {
            double wAtk = rival != null ? Math.Max(0, rival.baseAttackWeight) : 34;
            double wDef = rival != null ? Math.Max(0, rival.baseDefendWeight) : 33;
            double wMan = rival != null ? Math.Max(0, rival.baseManipulateWeight) : 33;

            double sum = wAtk + wDef + wMan;
            if (sum <= 0.0)
            {
                wAtk = 34; wDef = 33; wMan = 33;
                sum = 100;
            }

            // Normaliza base para 0..1
            double pAtk = wAtk / sum;
            double pDef = wDef / sum;
            double pMan = wMan / sum;

            float adapt = rival != null ? Math.Max(0f, Math.Min(1f, rival.adaptiveness)) : 0f;

            if (adapt > 0f && playerHistory != null && playerHistory.Count > 0)
            {
                int cAtk = 0, cDef = 0, cMan = 0;
                // Janela das últimas 6 jogadas para adaptação tática responsiva
                int start = Math.Max(0, playerHistory.Count - 6);
                for (int i = start; i < playerHistory.Count; i++)
                {
                    switch (playerHistory[i])
                    {
                        case DebateAction.Attack: cAtk++; break;
                        case DebateAction.Defend: cDef++; break;
                        case DebateAction.Manipulate: cMan++; break;
                    }
                }

                DebateAction dominantPlayerAction = DebateAction.Attack;
                if (cDef > cAtk && cDef >= cMan) dominantPlayerAction = DebateAction.Defend;
                else if (cMan > cAtk && cMan > cDef) dominantPlayerAction = DebateAction.Manipulate;

                DebateAction counter = GetCounterTo(dominantPlayerAction);

                // Move 'adapt' (escalado a no máximo 50% de deslocamento) na direção do counter
                double shift = adapt * 0.5;
                double tAtk = counter == DebateAction.Attack ? 1.0 : 0.0;
                double tDef = counter == DebateAction.Defend ? 1.0 : 0.0;
                double tMan = counter == DebateAction.Manipulate ? 1.0 : 0.0;

                pAtk = pAtk * (1.0 - shift) + tAtk * shift;
                pDef = pDef * (1.0 - shift) + tDef * shift;
                pMan = pMan * (1.0 - shift) + tMan * shift;
            }

            return NormalizeTo100(pAtk, pDef, pMan);
        }

        /// <summary>Sorteia uma ação respeitando estritamente as probabilidades fornecidas.</summary>
        public static DebateAction SampleAction(DebateActionProbabilities probs, Random rng)
        {
            int total = probs.Total;
            if (total <= 0) return DebateAction.Defend;

            int roll = (rng ?? new Random()).Next(0, total);
            if (roll < probs.attackPercent) return DebateAction.Attack;
            if (roll < probs.attackPercent + probs.defendPercent) return DebateAction.Defend;
            return DebateAction.Manipulate;
        }

        /// <summary>Determina a faixa de revelação a partir do Relacionamento (-100..+100) e da tabela configurada.</summary>
        public static DebateRevealLevel GetRevealLevel(int relation, IReadOnlyList<DebateRevealTier> tiers)
        {
            if (tiers == null || tiers.Count == 0)
                return DebateRevealLevel.Hidden;

            DebateRevealLevel bestLevel = DebateRevealLevel.Hidden;
            int bestMin = int.MinValue;

            for (int i = 0; i < tiers.Count; i++)
            {
                var t = tiers[i];
                if (t == null) continue;
                if (relation >= t.minRelation && t.minRelation >= bestMin)
                {
                    bestMin = t.minRelation;
                    bestLevel = t.level;
                }
            }

            return bestLevel;
        }

        /// <summary>Constrói a visão revelada das probabilidades reais para a UI.</summary>
        public static RevealedProbabilities BuildRevealedProbabilities(
            DebateActionProbabilities probs,
            int relation,
            IReadOnlyList<DebateRevealTier> tiers)
        {
            var level = GetRevealLevel(relation, tiers);
            var revealed = new RevealedProbabilities
            {
                revealLevel = level,
                hasTopAction = level != DebateRevealLevel.Hidden,
                topAction = probs.MostLikelyAction(),
                hasPercentages = level == DebateRevealLevel.RoundedPercentages || level == DebateRevealLevel.ExactPercentages,
                isRounded = level == DebateRevealLevel.RoundedPercentages
            };

            if (level == DebateRevealLevel.ExactPercentages)
            {
                revealed.attackPercent = probs.attackPercent;
                revealed.defendPercent = probs.defendPercent;
                revealed.manipulatePercent = probs.manipulatePercent;
            }
            else if (level == DebateRevealLevel.RoundedPercentages)
            {
                var rounded = RoundToTensSummingTo100(probs);
                revealed.attackPercent = rounded.attackPercent;
                revealed.defendPercent = rounded.defendPercent;
                revealed.manipulatePercent = rounded.manipulatePercent;
            }

            return revealed;
        }

        private static DebateActionProbabilities NormalizeTo100(double pAtk, double pDef, double pMan)
        {
            double sum = pAtk + pDef + pMan;
            if (sum <= 0.0) return new DebateActionProbabilities(34, 33, 33);

            double[] exact = { (pAtk / sum) * 100.0, (pDef / sum) * 100.0, (pMan / sum) * 100.0 };
            int[] floored = { (int)Math.Floor(exact[0]), (int)Math.Floor(exact[1]), (int)Math.Floor(exact[2]) };
            int remainder = 100 - (floored[0] + floored[1] + floored[2]);

            // Método dos maiores restos (garante soma = 100 exato)
            while (remainder > 0)
            {
                int bestIdx = 0;
                double bestFrac = -1.0;
                for (int i = 0; i < 3; i++)
                {
                    double frac = exact[i] - floored[i];
                    if (frac > bestFrac)
                    {
                        bestFrac = frac;
                        bestIdx = i;
                    }
                }
                floored[bestIdx]++;
                exact[bestIdx] = floored[bestIdx];
                remainder--;
            }

            return new DebateActionProbabilities(floored[0], floored[1], floored[2]);
        }

        private static DebateActionProbabilities RoundToTensSummingTo100(DebateActionProbabilities probs)
        {
            double[] tens = { probs.attackPercent / 10.0, probs.defendPercent / 10.0, probs.manipulatePercent / 10.0 };
            int[] floored = { (int)Math.Floor(tens[0]), (int)Math.Floor(tens[1]), (int)Math.Floor(tens[2]) };
            int remainder = 10 - (floored[0] + floored[1] + floored[2]);

            while (remainder > 0)
            {
                int bestIdx = 0;
                double bestFrac = -1.0;
                for (int i = 0; i < 3; i++)
                {
                    double frac = tens[i] - floored[i];
                    if (frac > bestFrac)
                    {
                        bestFrac = frac;
                        bestIdx = i;
                    }
                }
                floored[bestIdx]++;
                tens[bestIdx] = floored[bestIdx];
                remainder--;
            }

            return new DebateActionProbabilities(floored[0] * 10, floored[1] * 10, floored[2] * 10);
        }
    }
}
