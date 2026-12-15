using System;
using Mandato.Core;

namespace Mandato.Run
{
    public enum RunStatus
    {
        Ongoing,
        Defeat,
        Victory
    }

    [Serializable]
    public struct RunTermination
    {
        public RunStatus status;
        public string reason;

        public bool IsOngoing => status == RunStatus.Ongoing;
        public bool IsDefeat => status == RunStatus.Defeat;
        public bool IsVictory => status == RunStatus.Victory;

        public RunTermination(RunStatus status, string reason = "")
        {
            this.status = status;
            this.reason = reason ?? string.Empty;
        }

        public static RunTermination Ongoing => new RunTermination(RunStatus.Ongoing);
        public static RunTermination CreateDefeat(string reason) => new RunTermination(RunStatus.Defeat, reason);
        public static RunTermination CreateVictory(string reason = "Mandato Concluído com Sucesso!") => new RunTermination(RunStatus.Victory, reason);
    }

    public static class RunRules
    {
        public static RunTermination Evaluate(
            StatBlock stats,
            RunCalendar calendar,
            WarOutcome warOutcome = WarOutcome.None,
            ElectionOutcome electionOutcome = ElectionOutcome.None,
            bool hasPopularImmunity = false)
        {
            if (stats == null) return RunTermination.Ongoing;

            // Condições de Derrota por Atributos
            if (stats.economy <= StatBlock.MinValue)
                return RunTermination.CreateDefeat("Colapso Econômico: O país entrou em falência fiscal.");

            if (stats.popularApproval <= StatBlock.MinValue &&
                !(hasPopularImmunity && stats.internationalRelations >= 50))
                return RunTermination.CreateDefeat("Revolta Popular: O descontentamento generalizado levou ao impeachment.");

            if (stats.climaticChanges <= StatBlock.MinValue)
                return RunTermination.CreateDefeat("Colapso Climático: A degradação ambiental atingiu um ponto irreversível.");

            if (stats.internationalRelations <= StatBlock.MinValue)
                return RunTermination.CreateDefeat("Isolamento Internacional: O país sofreu sanções e perdeu apoio externo.");

            if (stats.corruption >= stats.GetMax(StatId.Corruption))
                return RunTermination.CreateDefeat("Escândalo de Corrupção: O governo ruiu diante de escândalos sistemáticos.");

            // Derrota na Guerra (barra do evento chegou a 0%)
            if (warOutcome == WarOutcome.Defeat)
                return RunTermination.CreateDefeat(WarRules.DefeatReason);

            // Conclusão dos 48 meses de mandato
            if (calendar != null && calendar.IsTermCompleted)
            {
                // Rendição: o mandato termina, mas com final ruim (país virou protetorado)
                if (warOutcome == WarOutcome.Surrendered)
                    return RunTermination.CreateDefeat(WarRules.ProtectorateReason);

                // Desfecho da Campanha Eleitoral de 2029 (None = campanha desativada → comportamento legado)
                if (electionOutcome == ElectionOutcome.SecretOverride)
                    return RunTermination.CreateVictory(ElectionRules.SecretOverrideReason);

                if (electionOutcome == ElectionOutcome.Reelected)
                    return RunTermination.CreateVictory(ElectionRules.VictoryReason);

                if (electionOutcome == ElectionOutcome.Defeated)
                    return RunTermination.CreateDefeat(ElectionRules.DefeatReason);

                return RunTermination.CreateVictory("Mandato Concluído: Você governou o país durante os 4 anos completos!");
            }

            return RunTermination.Ongoing;
        }
    }
}
