using NUnit.Framework;
using Mandato.Core;
using Mandato.Run;

namespace Mandato.Run.Tests
{
    public class RunRulesTests
    {
        [Test]
        public void NormalStats_ResultInOngoingStatus()
        {
            var stats = new StatBlock(50, 50, 50, 50, 0);
            var calendar = new RunCalendar(1);

            var result = RunRules.Evaluate(stats, calendar);

            Assert.AreEqual(RunStatus.Ongoing, result.status);
            Assert.IsTrue(result.IsOngoing);
        }

        [Test]
        public void ZeroEconomy_TriggersDefeat()
        {
            var stats = new StatBlock(50, 50, 50, 0, 0);
            var calendar = new RunCalendar(10);

            var result = RunRules.Evaluate(stats, calendar);

            Assert.AreEqual(RunStatus.Defeat, result.status);
            Assert.IsTrue(result.IsDefeat);
            StringAssert.Contains("Econômico", result.reason);
        }

        [Test]
        public void MaxCorruption_TriggersDefeat()
        {
            var stats = new StatBlock(50, 50, 50, 50, 100);
            var calendar = new RunCalendar(15);

            var result = RunRules.Evaluate(stats, calendar);

            Assert.AreEqual(RunStatus.Defeat, result.status);
            Assert.IsTrue(result.IsDefeat);
            StringAssert.Contains("Corrupção", result.reason);
        }

        [Test]
        public void Completing48Months_WithCampaignDisabled_TriggersLegacyVictory()
        {
            var stats = new StatBlock(50, 50, 50, 50, 20);
            var calendar = new RunCalendar(49); // mês 49 significa que o mês 48 foi concluído

            var result = RunRules.Evaluate(stats, calendar, WarOutcome.None, ElectionOutcome.None);

            Assert.AreEqual(RunStatus.Victory, result.status);
            Assert.IsTrue(result.IsVictory);
        }

        [Test]
        public void Completing48Months_WithElectionOutcomes_ResolvesVictoryOrDefeat()
        {
            var stats = new StatBlock(50, 50, 50, 50, 20);
            var calendar = new RunCalendar(49);

            var reelected = RunRules.Evaluate(stats, calendar, WarOutcome.None, ElectionOutcome.Reelected);
            Assert.AreEqual(RunStatus.Victory, reelected.status);
            StringAssert.Contains("Reeleição", reelected.reason);

            var defeated = RunRules.Evaluate(stats, calendar, WarOutcome.None, ElectionOutcome.Defeated);
            Assert.AreEqual(RunStatus.Defeat, defeated.status);
            StringAssert.Contains("Derrota Eleitoral", defeated.reason);

            var secret = RunRules.Evaluate(stats, calendar, WarOutcome.None, ElectionOutcome.SecretOverride);
            Assert.AreEqual(RunStatus.Victory, secret.status);

            // Rendição na guerra mantém precedência sobre vitória eleitoral
            var surrendered = RunRules.Evaluate(stats, calendar, WarOutcome.Surrendered, ElectionOutcome.Reelected);
            Assert.AreEqual(RunStatus.Defeat, surrendered.status);
        }
    }
}
