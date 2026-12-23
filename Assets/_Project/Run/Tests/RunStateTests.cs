using NUnit.Framework;
using Mandato.Core;
using Mandato.Run;

namespace Mandato.Run.Tests
{
    public class RunStateTests
    {
        [Test]
        public void FullRunSimulation_48Months_LeadsToVictory()
        {
            var run = new RunState(seed: 12345);

            Assert.IsTrue(run.termination.IsOngoing);
            Assert.AreEqual(1, run.calendar.currentMonthIndex);

            // Simula 48 meses de mandato com decisões estáveis + campanha eleitoral no ano 4
            for (int month = 1; month <= 48; month++)
            {
                Assert.IsTrue(run.termination.IsOngoing, $"Deveria estar em andamento no mês {month}");

                // Aplica pequenas variações saudáveis
                run.ApplyStatDelta(StatId.PopularApproval, (month % 2 == 0) ? 2 : -1);
                run.ApplyStatDelta(StatId.Economy, 1);
                run.ApplyPoliticalDelta(1, 0);

                // No ano 4 (2029), conclui o briefing, converte fundos e vence o debate no mês 42
                if (run.election.isActive)
                {
                    if (!run.election.isConversionUnlocked)
                        ElectionRules.UnlockConversion(run);
                    if (month == 42 && !run.election.debateCompleted)
                        ElectionRules.ApplyDebateResult(run, new[] { true, true, true, true, true }); // +100 Debate
                    ElectionRules.Convert(run); // +2 Fundos, -1 Eco, +1 Corr
                }

                run.AdvanceMonth();
            }

            // Após avançar o 48º mês (chegando ao mês 49)
            Assert.AreEqual(49, run.calendar.currentMonthIndex);
            Assert.AreEqual(ElectionOutcome.Reelected, run.election.outcome);
            Assert.IsTrue(run.termination.IsVictory);
            Assert.IsFalse(run.termination.IsOngoing);
        }

        [Test]
        public void FullRunSimulation_48Months_WithCampaignDisabled_LeadsToLegacyVictory()
        {
            var run = new RunState(seed: 12345);
            run.electionBalance = Mandato.Content.ElectionBalance.CreateDefault();
            run.electionBalance.campaignEnabled = false;

            for (int month = 1; month <= 48; month++)
            {
                Assert.IsTrue(run.termination.IsOngoing);
                run.AdvanceMonth();
            }

            Assert.AreEqual(49, run.calendar.currentMonthIndex);
            Assert.AreEqual(ElectionOutcome.None, run.election.outcome);
            Assert.IsTrue(run.termination.IsVictory);
        }

        [Test]
        public void CorruptionSpike_AtMonth20_LeadsToDefeat()
        {
            var run = new RunState();

            // Avança até o mês 20
            for (int i = 1; i < 20; i++)
            {
                run.AdvanceMonth();
            }

            Assert.AreEqual(20, run.calendar.currentMonthIndex);
            Assert.IsTrue(run.termination.IsOngoing);

            // Escândalo massivo de corrupção
            run.ApplyStatDelta(StatId.Corruption, 100);

            Assert.IsTrue(run.termination.IsDefeat);
            Assert.IsFalse(run.termination.IsOngoing);
            StringAssert.Contains("Corrupção", run.termination.reason);

            // Tentar avançar o mês após derrota não altera o estado
            run.AdvanceMonth();
            Assert.AreEqual(20, run.calendar.currentMonthIndex);
        }

        [Test]
        public void Snapshot_CapturesStateWithoutDirectCoupling()
        {
            var run = new RunState();
            run.ApplyStatDelta(StatId.Economy, 25);
            run.ApplyPoliticalDelta(5, -4);

            RunSnapshot snapshot = run.GetSnapshot();

            Assert.AreEqual(75, snapshot.Stats.economy);
            Assert.AreEqual(5, snapshot.PoliticalAxis.x);
            Assert.AreEqual(-4, snapshot.PoliticalAxis.y);
            Assert.AreEqual("01/2026", snapshot.DisplayDate);
            Assert.IsTrue(snapshot.IsOngoing);
            Assert.IsFalse(snapshot.IsDefeat);

            // Modificar a run depois não altera o snapshot já emitido
            run.ApplyStatDelta(StatId.Economy, -30);
            Assert.AreEqual(75, snapshot.Stats.economy);
        }

        [Test]
        public void MonthDecisionRecord_AddAndRetrieve_WorksCorrectly()
        {
            var run = new RunState();
            var record1 = new MonthDecisionRecord
            {
                monthIndex = 1,
                cardId = "card_01",
                title = "Reforma Tributária",
                npcName = "Ministro da Fazenda",
                isApproved = true,
                choiceLabel = "Aprovar Projeto",
                stat1Text = "+10 Economia",
                stat1Positive = true
            };

            run.RecordMonthDecision(record1);

            var retrieved = run.GetDecisionForMonth(1);
            Assert.IsNotNull(retrieved);
            Assert.AreEqual("Reforma Tributária", retrieved.title);
            Assert.AreEqual("Ministro da Fazenda", retrieved.npcName);
            Assert.IsTrue(retrieved.isApproved);
            Assert.AreEqual("+10 Economia", retrieved.stat1Text);

            // Substitui caso já exista para o mesmo mês
            var record1Updated = new MonthDecisionRecord
            {
                monthIndex = 1,
                cardId = "card_01_alt",
                title = "Reforma Tributária Atualizada",
                isApproved = false
            };
            run.RecordMonthDecision(record1Updated);
            Assert.AreEqual(1, run.pastDecisions.Count);
            Assert.AreEqual("Reforma Tributária Atualizada", run.GetDecisionForMonth(1).title);
            Assert.IsFalse(run.GetDecisionForMonth(1).isApproved);
        }

        [Test]
        public void RunSaveData_PersistsPastDecisionsCorrectly()
        {
            var run = new RunState();
            run.RecordMonthDecision(new MonthDecisionRecord
            {
                monthIndex = 1,
                title = "Decisão 1",
                isApproved = true
            });
            run.RecordMonthDecision(new MonthDecisionRecord
            {
                monthIndex = 2,
                title = "Festa Corporativa",
                isEvent = true,
                isApproved = true
            });

            var deck = new DeckState();
            var saveData = RunSaveData.FromRuntime(run, deck);

            Assert.IsNotNull(saveData.pastDecisions);
            Assert.AreEqual(2, saveData.pastDecisions.Count);
            Assert.AreEqual("Decisão 1", saveData.pastDecisions[0].title);
            Assert.AreEqual("Festa Corporativa", saveData.pastDecisions[1].title);
            Assert.IsTrue(saveData.pastDecisions[1].isEvent);

            var restoredRun = new RunState();
            saveData.ApplyToRuntime(restoredRun, deck);

            Assert.AreEqual(2, restoredRun.pastDecisions.Count);
            var dec2 = restoredRun.GetDecisionForMonth(2);
            Assert.IsNotNull(dec2);
            Assert.AreEqual("Festa Corporativa", dec2.title);
            Assert.IsTrue(dec2.isEvent);
        }

        [Test]
        public void RecordStatHistoryPoint_AppendsOnlyWhenValuesChange()
        {
            var run = new RunState();

            Assert.IsTrue(run.RecordStatHistoryPoint());
            Assert.IsFalse(run.RecordStatHistoryPoint());
            Assert.AreEqual(1, run.statHistory.Count);
            Assert.AreEqual(50, run.statHistory[0].economy);

            run.ApplyStatDelta(StatId.Economy, -5);
            Assert.IsTrue(run.RecordStatHistoryPoint());
            Assert.AreEqual(2, run.statHistory.Count);
            Assert.AreEqual(45, run.statHistory[1].economy);
        }

        [Test]
        public void RecordStatHistoryPoint_CapPreservesInitialPoint()
        {
            var run = new RunState();
            Assert.IsTrue(run.RecordStatHistoryPoint());
            int initialEconomy = run.statHistory[0].economy;

            for (int i = 1; i <= RunState.MaxStatHistoryPoints + 25; i++)
            {
                run.stats.Set(StatId.Economy, (i % 2 == 0) ? 40 : 60);
                run.RecordStatHistoryPoint();
            }

            Assert.AreEqual(RunState.MaxStatHistoryPoints, run.statHistory.Count);
            Assert.AreEqual(initialEconomy, run.statHistory[0].economy);
        }

        [Test]
        public void GetSnapshot_ExposesStatHistory()
        {
            var run = new RunState();
            run.RecordStatHistoryPoint();
            run.ApplyStatDelta(StatId.Economy, 10);
            run.RecordStatHistoryPoint();

            var snapshot = run.GetSnapshot();

            Assert.AreEqual(run.statHistory.Count, snapshot.StatHistory.Count);
            Assert.AreEqual(50, snapshot.StatHistory[0].economy);
            Assert.AreEqual(60, snapshot.StatHistory[1].economy);
        }

        [Test]
        public void Reset_ClearsStatHistory()
        {
            var run = new RunState();
            run.RecordStatHistoryPoint();
            run.ApplyStatDelta(StatId.Economy, 10);
            run.RecordStatHistoryPoint();
            Assert.AreEqual(2, run.statHistory.Count);

            run.Reset();
            Assert.AreEqual(0, run.statHistory.Count);
        }

        [Test]
        public void RunSaveData_PersistsStatHistoryCorrectly()
        {
            var run = new RunState();
            run.RecordStatHistoryPoint();
            run.ApplyStatDelta(StatId.PopularApproval, -8);
            run.RecordStatHistoryPoint();

            var deck = new DeckState();
            var saveData = RunSaveData.FromRuntime(run, deck);
            var restoredRun = new RunState();
            saveData.ApplyToRuntime(restoredRun, deck);

            Assert.AreEqual(2, restoredRun.statHistory.Count);
            Assert.AreEqual(50, restoredRun.statHistory[0].popularApproval);
            Assert.AreEqual(42, restoredRun.statHistory[1].popularApproval);
        }
    }
}
