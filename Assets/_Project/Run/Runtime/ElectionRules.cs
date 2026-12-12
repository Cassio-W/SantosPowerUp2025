using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;

namespace Mandato.Run
{
    /// <summary>
    /// Estado mutável da Campanha Eleitoral de 2029 na run.
    /// <see cref="debatePerformance"/> é variável oculta durante o jogo e só aparece na apuração final.
    /// </summary>
    [Serializable]
    public class ElectionState
    {
        public bool isActive = false;
        public bool isConversionUnlocked = false;
        public int campaignFunds = 0;
        public int conversionsThisMonth = 0;
        public string rivalNpcId = string.Empty;
        public bool debateCompleted = false;
        public bool[] md3Results = new bool[5];
        public int debatePerformance = 0;
        public ElectionOutcome outcome = ElectionOutcome.None;
        public int finalScore = 0;

        /// <summary>Verdadeiro se a campanha está ativa ou já foi apurada nesta run.</summary>
        public bool HasStarted => isActive || outcome != ElectionOutcome.None;

        public ElectionState Clone()
        {
            return new ElectionState
            {
                isActive = isActive,
                isConversionUnlocked = isConversionUnlocked,
                campaignFunds = campaignFunds,
                conversionsThisMonth = conversionsThisMonth,
                rivalNpcId = rivalNpcId ?? string.Empty,
                debateCompleted = debateCompleted,
                md3Results = md3Results != null ? (bool[])md3Results.Clone() : new bool[5],
                debatePerformance = debatePerformance,
                outcome = outcome,
                finalScore = finalScore
            };
        }
    }

    /// <summary>Resultado da tentativa de conversão de recursos na HUD durante a campanha.</summary>
    [Serializable]
    public class CampaignConversionResult
    {
        public bool success;
        public string failReason = string.Empty;
        public int economySpent;
        public int fundsGained;
        public int corruptionGained;
        public int totalFunds;
    }

    /// <summary>
    /// Regras puras e determinísticas da Campanha Eleitoral de 2029 (sem Unity, sem cenas).
    /// </summary>
    public static class ElectionRules
    {
        public const string CampaignTutorialTag = "CampaignTutorial";
        public const string VictoryReason = "Reeleição Conquistada: sua chapa superou a meta nas urnas de 2029 e garantiu um novo mandato!";
        public const string DefeatReason = "Derrota Eleitoral: sua chapa não atingiu a taxa de elegibilidade necessária nas urnas de 2029.";
        public const string SecretOverrideReason = "Desfecho Extraordinário: acontecimentos decisivos sobrescreveram o resultado das eleições de 2029!";

        public static ElectionBalance BalanceOf(RunState run) => run?.electionBalance ?? ElectionBalance.CreateDefault();

        /// <summary>
        /// Verifica se uma carta é a carta-tutorial da Campanha Eleitoral.
        /// </summary>
        public static bool IsCampaignTutorialCard(CardDefinition card, RunState run = null)
        {
            if (card == null) return false;
            if (string.Equals(card.categoryTag, CampaignTutorialTag, StringComparison.OrdinalIgnoreCase))
                return true;

            var balance = BalanceOf(run);
            string expectedId = balance.GetTutorialCardId();
            return !string.IsNullOrEmpty(expectedId) &&
                   string.Equals(card.id, expectedId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Inicia a Campanha Eleitoral (normalmente ao entrar no mês 37 — Janeiro/2029).
        /// Escolhe o rival do quadrante oposto, trava o eixo político, ativa o evento de campanha
        /// e agenda o Debate na TV para o mês configurado (padrão: mês 42).
        /// </summary>
        public static bool TryStartCampaign(RunState run)
        {
            if (run == null || !run.termination.IsOngoing) return false;

            var balance = BalanceOf(run);
            if (!balance.campaignEnabled) return false;
            if (run.election != null && run.election.HasStarted) return false;

            int md3Count = Math.Max(1, balance.md3Count);
            run.election = new ElectionState
            {
                isActive = true,
                isConversionUnlocked = !balance.requireTutorialBeforeConversion,
                campaignFunds = 0,
                conversionsThisMonth = 0,
                rivalNpcId = SelectRivalId(run, balance),
                debateCompleted = false,
                md3Results = new bool[md3Count],
                debatePerformance = 0,
                outcome = ElectionOutcome.None,
                finalScore = 0
            };

            run.LockPoliticalAxis();

            if (!run.activeEvents.Exists(e => string.Equals(e.eventId, MonthlyEffectsResolver.CampaignEventId, StringComparison.OrdinalIgnoreCase)))
            {
                run.TriggerEvent(MonthlyEffectsResolver.CampaignEventId, duration: 12);
            }

            if (!string.IsNullOrEmpty(balance.debateEventId) && balance.debateMonthIndex >= run.calendar.currentMonthIndex)
            {
                run.ScheduleEventForMonth(balance.debateEventId, balance.debateMonthIndex);
            }

            return true;
        }

        /// <summary>
        /// Seleciona o rival da run: prioriza candidatos do quadrante político oposto ao do jogador,
        /// usando distância ideológica e desempate determinístico pelo seed da run.
        /// </summary>
        public static string SelectRivalId(RunState run, ElectionBalance balance)
        {
            if (balance == null || balance.rivals == null || balance.rivals.Count == 0)
                return string.Empty;

            string playerQuadrant = run?.politicalAxis?.Quadrant ?? "Centro";
            string oppositeQuadrant = GetOppositeQuadrant(playerQuadrant);

            // 1. Correspondência exata com o quadrante oposto
            var exactMatches = new List<DebateRivalConfig>();
            for (int i = 0; i < balance.rivals.Count; i++)
            {
                var r = balance.rivals[i];
                if (r == null || string.IsNullOrEmpty(r.GetNpcId())) continue;
                if (!string.IsNullOrEmpty(oppositeQuadrant) &&
                    string.Equals(r.preferredQuadrant, oppositeQuadrant, StringComparison.OrdinalIgnoreCase))
                {
                    exactMatches.Add(r);
                }
            }

            if (exactMatches.Count > 0)
            {
                int idx = DeterministicIndex(run != null ? run.seed : 0, exactMatches.Count);
                return exactMatches[idx].GetNpcId();
            }

            // 2. Fallback: maior distância ideológica (se NPC tiver politicalBias) ou diferente do quadrante atual
            int playerX = run?.politicalAxis?.x ?? 0;
            int playerY = run?.politicalAxis?.y ?? 0;
            int bestDistSq = -1;
            var bestCandidates = new List<DebateRivalConfig>();

            for (int i = 0; i < balance.rivals.Count; i++)
            {
                var r = balance.rivals[i];
                if (r == null || string.IsNullOrEmpty(r.GetNpcId())) continue;

                int distSq;
                if (r.npc != null)
                {
                    int dx = r.npc.politicalBiasX - playerX;
                    int dy = r.npc.politicalBiasY - playerY;
                    distSq = dx * dx + dy * dy;
                }
                else
                {
                    distSq = !string.Equals(r.preferredQuadrant, playerQuadrant, StringComparison.OrdinalIgnoreCase) ? 100 : 0;
                }

                if (distSq > bestDistSq)
                {
                    bestDistSq = distSq;
                    bestCandidates.Clear();
                    bestCandidates.Add(r);
                }
                else if (distSq == bestDistSq)
                {
                    bestCandidates.Add(r);
                }
            }

            if (bestCandidates.Count == 0) return string.Empty;
            int chosenIndex = DeterministicIndex(run != null ? run.seed : 0, bestCandidates.Count);
            return bestCandidates[chosenIndex].GetNpcId();
        }

        public static string GetOppositeQuadrant(string quadrant)
        {
            if (string.IsNullOrEmpty(quadrant)) return string.Empty;

            if (string.Equals(quadrant, "Esquerda Autoritária", StringComparison.OrdinalIgnoreCase))
                return "Direita Liberal";
            if (string.Equals(quadrant, "Direita Liberal", StringComparison.OrdinalIgnoreCase))
                return "Esquerda Autoritária";
            if (string.Equals(quadrant, "Esquerda Libertária", StringComparison.OrdinalIgnoreCase))
                return "Direita Autoritária";
            if (string.Equals(quadrant, "Direita Autoritária", StringComparison.OrdinalIgnoreCase))
                return "Esquerda Libertária";
            if (string.Equals(quadrant, "Centro-Esquerda", StringComparison.OrdinalIgnoreCase))
                return "Direita Liberal";
            if (string.Equals(quadrant, "Centro-Direita", StringComparison.OrdinalIgnoreCase))
                return "Esquerda Libertária";
            if (string.Equals(quadrant, "Governança Autoritária", StringComparison.OrdinalIgnoreCase))
                return "Esquerda Libertária";
            if (string.Equals(quadrant, "Governança Liberal", StringComparison.OrdinalIgnoreCase))
                return "Direita Autoritária";

            return string.Empty;
        }

        /// <summary>Libera a conversão de recursos na HUD após conclusão do tutorial introdutório.</summary>
        public static bool UnlockConversion(RunState run)
        {
            if (run == null || run.election == null || !run.election.isActive) return false;
            run.election.isConversionUnlocked = true;
            return true;
        }

        /// <summary>Verifica se o jogador pode realizar uma conversão de Economia → Fundos de Campanha agora.</summary>
        public static bool CanConvert(RunState run, out string blockReason)
        {
            blockReason = string.Empty;

            if (run == null || !run.termination.IsOngoing)
            {
                blockReason = "Partida encerrada.";
                return false;
            }

            var balance = BalanceOf(run);
            if (!balance.campaignEnabled || run.election == null || !run.election.isActive)
            {
                blockReason = "Campanha eleitoral inativa.";
                return false;
            }

            if (!run.election.isConversionUnlocked)
            {
                blockReason = "Conclua o briefing da campanha para liberar a conversão.";
                return false;
            }

            if (balance.maxConversionsPerMonth > 0 && run.election.conversionsThisMonth >= balance.maxConversionsPerMonth)
            {
                blockReason = $"Limite mensal de {balance.maxConversionsPerMonth} conversões atingido.";
                return false;
            }

            if (run.stats.economy - balance.economyCostPerConversion < balance.minEconomyAfterConversion)
            {
                blockReason = $"Economia no piso mínimo de segurança ({balance.minEconomyAfterConversion}%).";
                return false;
            }

            int maxCorruption = run.stats.GetMax(StatId.Corruption);
            if (balance.blockIfCorruptionWouldMax &&
                run.stats.corruption + balance.corruptionPerConversion >= maxCorruption)
            {
                blockReason = "Risco imediato de escândalo máximo de Corrupção.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Executa 1 conversão: sacrifica Economia, gera pontos de Fundo de Campanha e adiciona Corrupção.
        /// Gasto voluntário: não é bloqueado por preventStatLossThisMonth.
        /// </summary>
        public static CampaignConversionResult Convert(RunState run)
        {
            var result = new CampaignConversionResult();

            if (!CanConvert(run, out string reason))
            {
                result.failReason = reason;
                result.totalFunds = run?.election?.campaignFunds ?? 0;
                return result;
            }

            var balance = BalanceOf(run);
            run.stats.ApplyDelta(StatId.Economy, -balance.economyCostPerConversion);
            if (balance.corruptionPerConversion > 0)
            {
                run.stats.ApplyDelta(StatId.Corruption, balance.corruptionPerConversion);
            }

            run.election.campaignFunds += balance.fundsPerConversion;
            run.election.conversionsThisMonth++;

            run.UpdateTermination();

            result.success = true;
            result.economySpent = balance.economyCostPerConversion;
            result.fundsGained = balance.fundsPerConversion;
            result.corruptionGained = balance.corruptionPerConversion;
            result.totalFunds = run.election.campaignFunds;
            return result;
        }

        /// <summary>
        /// Registra o resultado das 5 MD3 do Debate na TV e calcula a variável oculta Desempenho no Debate.
        /// Idempotente: ignora chamadas repetidas após o debate já ter sido concluído.
        /// </summary>
        public static bool ApplyDebateResult(RunState run, bool[] md3Results)
        {
            if (run == null || run.election == null) return false;
            if (run.election.debateCompleted) return false;

            var balance = BalanceOf(run);
            int expectedCount = Math.Max(1, balance.md3Count);
            var normalized = new bool[expectedCount];
            int wins = 0;

            if (md3Results != null)
            {
                int copyLen = Math.Min(expectedCount, md3Results.Length);
                for (int i = 0; i < copyLen; i++)
                {
                    normalized[i] = md3Results[i];
                    if (normalized[i]) wins++;
                }
            }

            run.election.md3Results = normalized;
            run.election.debatePerformance = wins * Math.Max(0, balance.bonusPerMd3Win);
            run.election.debateCompleted = true;
            return true;
        }

        /// <summary>
        /// Taxa de elegibilidade visível durante a campanha (exclui Desempenho no Debate, que é oculto).
        /// </summary>
        public static int ComputeVisibleScore(RunState run)
        {
            if (run == null || run.stats == null) return 0;
            var balance = BalanceOf(run);
            int funds = run.election != null ? run.election.campaignFunds : 0;
            int weightedCorruption = (int)Math.Round(run.stats.corruption * balance.corruptionWeight, MidpointRounding.AwayFromZero);
            return run.stats.popularApproval + funds - weightedCorruption;
        }

        /// <summary>
        /// Cálculo final de verificação nas urnas: (Popularidade + Fundos + Desempenho no Debate) - Corrupção ponderada.
        /// </summary>
        public static int ComputeFinalScore(RunState run)
        {
            if (run == null || run.stats == null) return 0;
            int debate = run.election != null ? run.election.debatePerformance : 0;
            return ComputeVisibleScore(run) + debate;
        }

        /// <summary>
        /// Verifica se alguma questline configurada como final secreto foi concluída nesta run.
        /// </summary>
        public static bool HasSecretOverride(RunState run, out string matchedQuestId)
        {
            matchedQuestId = string.Empty;
            if (run == null) return false;

            var balance = BalanceOf(run);
            var questIds = balance.GetSecretOverrideQuestIds();
            for (int i = 0; i < questIds.Count; i++)
            {
                if (run.IsQuestCompleted(questIds[i]))
                {
                    matchedQuestId = questIds[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Apura o resultado eleitoral no encerramento do 12º mês do 4º ano (mês 48).
        /// Checa primeiro finais secretos; caso contrário exige saldo ESTRITAMENTE MAIOR que victoryThreshold (> 180).
        /// </summary>
        public static ElectionOutcome ResolveElection(RunState run)
        {
            if (run == null) return ElectionOutcome.None;

            var balance = BalanceOf(run);
            if (!balance.campaignEnabled) return ElectionOutcome.None;

            if (run.election == null)
                run.election = new ElectionState();

            if (run.election.outcome != ElectionOutcome.None)
                return run.election.outcome;

            if (run.HasPerk("UrnaAbencoada"))
            {
                run.stats.ApplyDelta(StatId.PopularApproval, 10);
            }

            int score = ComputeFinalScore(run);
            run.election.finalScore = score;
            run.election.isActive = false;

            if (HasSecretOverride(run, out _))
            {
                run.election.outcome = ElectionOutcome.SecretOverride;
            }
            else if (score > balance.victoryThreshold)
            {
                run.election.outcome = ElectionOutcome.Reelected;
            }
            else
            {
                run.election.outcome = ElectionOutcome.Defeated;
            }

            return run.election.outcome;
        }

        /// <summary>Limpa contadores mensais ao encerrar um mês.</summary>
        public static void OnMonthEnd(RunState run)
        {
            if (run?.election == null) return;
            run.election.conversionsThisMonth = 0;
        }

        /// <summary>Gera o snapshot somente-leitura para UI e Tela Final.</summary>
        public static ElectionSnapshot CreateSnapshot(RunState run)
        {
            if (run == null || run.election == null)
                return ElectionSnapshot.Inactive;

            var balance = BalanceOf(run);
            var e = run.election;
            if (!e.HasStarted && !balance.campaignEnabled)
                return ElectionSnapshot.Inactive;

            bool canConvert = CanConvert(run, out string blockReason);
            int currentMonth = run.calendar != null ? run.calendar.currentMonthIndex : 1;
            int monthsUntilDebate = e.debateCompleted ? 0 : Math.Max(0, balance.debateMonthIndex - currentMonth);
            int visibleScore = ComputeVisibleScore(run);
            int finalScore = e.outcome != ElectionOutcome.None ? e.finalScore : ComputeFinalScore(run);
            var rivalCfg = balance.FindRival(e.rivalNpcId);
            string rivalDisplayName = rivalCfg != null ? rivalCfg.GetDisplayName() : e.rivalNpcId;

            return new ElectionSnapshot(
                isActive: e.isActive,
                isConversionUnlocked: e.isConversionUnlocked,
                campaignFunds: e.campaignFunds,
                visibleScore: visibleScore,
                threshold: balance.victoryThreshold,
                finalScore: finalScore,
                isDebateDone: e.debateCompleted,
                debateMonthIndex: balance.debateMonthIndex,
                monthsUntilDebate: monthsUntilDebate,
                debateMd3Results: e.md3Results,
                debatePerformance: e.debatePerformance,
                outcome: e.outcome,
                rivalNpcId: e.rivalNpcId,
                canConvert: canConvert,
                convertBlockReason: blockReason,
                economyCostPerConversion: balance.economyCostPerConversion,
                fundsPerConversion: balance.fundsPerConversion,
                corruptionPerConversion: balance.corruptionPerConversion,
                conversionsThisMonth: e.conversionsThisMonth,
                maxConversionsPerMonth: balance.maxConversionsPerMonth,
                rivalDisplayName: rivalDisplayName
            );
        }

        private static int DeterministicIndex(int seed, int count)
        {
            if (count <= 1) return 0;
            int mixed = seed == 0 ? 7919 : seed;
            mixed = Math.Abs(unchecked(mixed * 486187739 + 104729));
            return mixed % count;
        }
    }
}
