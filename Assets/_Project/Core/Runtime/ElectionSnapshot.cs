using System;

namespace Mandato.Core
{
    /// <summary>
    /// Desfecho da Campanha Eleitoral do 4º ano (2029).
    /// <c>None</c> significa "sem desfecho" no estado da run (campanha não encerrada ou desativada)
    /// e "sem exigência" quando usado como requisito em um final.
    /// </summary>
    public enum ElectionOutcome
    {
        None = 0,
        Reelected = 1,
        Defeated = 2,
        SecretOverride = 3
    }

    /// <summary>
    /// Ações do minigame de Debate Presidencial (Pedra-Papel-Tesoura):
    /// Atacar vence Manipular; Manipular vence Defender; Defender vence Atacar.
    /// </summary>
    public enum DebateAction
    {
        Attack = 0,
        Defend = 1,
        Manipulate = 2
    }

    /// <summary>
    /// Grau de revelação das probabilidades do rival no Debate, derivado do Relacionamento com o candidato.
    /// </summary>
    public enum DebateRevealLevel
    {
        Hidden = 0,
        TopActionOnly = 1,
        RoundedPercentages = 2,
        ExactPercentages = 3
    }

    public static class DebateActionExtensions
    {
        public static string DisplayName(this DebateAction action)
        {
            return action switch
            {
                DebateAction.Attack => "Atacar",
                DebateAction.Defend => "Defender",
                DebateAction.Manipulate => "Manipular",
                _ => string.Empty
            };
        }
    }

    /// <summary>
    /// Visão somente-leitura do estado eleitoral para a UI (Monitor CRT e Tela Final).
    /// <see cref="DebatePerformance"/> permanece oculto durante a partida e só deve ser exibido na tela de apuração final.
    /// </summary>
    [Serializable]
    public class ElectionSnapshot
    {
        public bool IsActive { get; }
        public bool IsConversionUnlocked { get; }
        public int CampaignFunds { get; }

        /// <summary>Taxa de elegibilidade visível durante a campanha: (Popularidade + Fundos) - Corrupção ponderada (sem o Debate oculto).</summary>
        public int VisibleScore { get; }

        /// <summary>Limiar de vitória (o saldo final precisa ser ESTRITAMENTE MAIOR que este valor).</summary>
        public int Threshold { get; }

        /// <summary>Pontuação final consolidada na apuração (inclui o Desempenho no Debate).</summary>
        public int FinalScore { get; }

        public bool IsDebateDone { get; }
        public int DebateMonthIndex { get; }
        public int MonthsUntilDebate { get; }
        public bool[] DebateMd3Results { get; }
        public int DebateMd3Wins { get; }

        /// <summary>Variável oculta de Desempenho no Debate (exibida apenas na tela de apuração final).</summary>
        public int DebatePerformance { get; }

        public ElectionOutcome Outcome { get; }
        public string RivalNpcId { get; }
        public string RivalDisplayName { get; }

        public bool CanConvert { get; }
        public string ConvertBlockReason { get; }
        public int EconomyCostPerConversion { get; }
        public int FundsPerConversion { get; }
        public int CorruptionPerConversion { get; }
        public int ConversionsThisMonth { get; }
        public int MaxConversionsPerMonth { get; }

        public ElectionSnapshot(
            bool isActive,
            bool isConversionUnlocked,
            int campaignFunds,
            int visibleScore,
            int threshold,
            int finalScore,
            bool isDebateDone,
            int debateMonthIndex,
            int monthsUntilDebate,
            bool[] debateMd3Results,
            int debatePerformance,
            ElectionOutcome outcome,
            string rivalNpcId,
            bool canConvert,
            string convertBlockReason,
            int economyCostPerConversion = 1,
            int fundsPerConversion = 3,
            int corruptionPerConversion = 1,
            int conversionsThisMonth = 0,
            int maxConversionsPerMonth = 0,
            string rivalDisplayName = "")
        {
            IsActive = isActive;
            IsConversionUnlocked = isConversionUnlocked;
            CampaignFunds = campaignFunds < 0 ? 0 : campaignFunds;
            VisibleScore = visibleScore;
            Threshold = threshold;
            FinalScore = finalScore;
            IsDebateDone = isDebateDone;
            DebateMonthIndex = debateMonthIndex;
            MonthsUntilDebate = monthsUntilDebate < 0 ? 0 : monthsUntilDebate;
            DebateMd3Results = debateMd3Results != null ? (bool[])debateMd3Results.Clone() : Array.Empty<bool>();

            int wins = 0;
            for (int i = 0; i < DebateMd3Results.Length; i++)
            {
                if (DebateMd3Results[i]) wins++;
            }
            DebateMd3Wins = wins;

            DebatePerformance = debatePerformance < 0 ? 0 : debatePerformance;
            Outcome = outcome;
            RivalNpcId = rivalNpcId ?? string.Empty;
            RivalDisplayName = !string.IsNullOrEmpty(rivalDisplayName) ? rivalDisplayName : RivalNpcId;
            CanConvert = canConvert;
            ConvertBlockReason = convertBlockReason ?? string.Empty;
            EconomyCostPerConversion = economyCostPerConversion < 0 ? 0 : economyCostPerConversion;
            FundsPerConversion = fundsPerConversion < 0 ? 0 : fundsPerConversion;
            CorruptionPerConversion = corruptionPerConversion < 0 ? 0 : corruptionPerConversion;
            ConversionsThisMonth = conversionsThisMonth < 0 ? 0 : conversionsThisMonth;
            MaxConversionsPerMonth = maxConversionsPerMonth < 0 ? 0 : maxConversionsPerMonth;
        }

        public static ElectionSnapshot Inactive => new ElectionSnapshot(
            isActive: false,
            isConversionUnlocked: false,
            campaignFunds: 0,
            visibleScore: 0,
            threshold: 180,
            finalScore: 0,
            isDebateDone: false,
            debateMonthIndex: 42,
            monthsUntilDebate: 0,
            debateMd3Results: Array.Empty<bool>(),
            debatePerformance: 0,
            outcome: ElectionOutcome.None,
            rivalNpcId: string.Empty,
            canConvert: false,
            convertBlockReason: "Campanha eleitoral inativa."
        );
    }
}
