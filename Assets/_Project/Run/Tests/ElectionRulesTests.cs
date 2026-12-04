using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using NUnit.Framework;

namespace Mandato.Run.Tests
{
    [TestFixture]
    public class ElectionRulesTests
    {
        [Test]
        public void EnteringMonth37_StartsCampaign_LocksAxis_SelectsOppositeRival_AndSchedulesDebateAtMonth42()
        {
            var run = new RunState(seed: 42);
            run.politicalAxis = new PoliticalAxis(-6, 6); // Esquerda Autoritária -> rival oposto: Direita Liberal
            run.calendar.currentMonthIndex = 36;

            var report = run.AdvanceMonth();

            Assert.AreEqual(37, run.calendar.currentMonthIndex);
            Assert.IsTrue(report.electionStarted);
            Assert.IsTrue(run.election.isActive);
            Assert.IsFalse(run.election.isConversionUnlocked, "Conversão deve começar travada até o tutorial da campanha.");
            Assert.IsTrue(run.politicalAxis.isLocked, "Eixo político deve ser travado na Campanha Eleitoral.");
            Assert.AreEqual("rival_direita_liberal", run.election.rivalNpcId);
            Assert.IsTrue(run.IsEventScheduledOnMonth(42, out string debateId));
            Assert.AreEqual("ElectionDebate", debateId);
        }

        [Test]
        public void Conversion_BlockedBeforeTutorial_AndWorksAfterUnlock()
        {
            var run = new RunState(seed: 7);
            run.stats.economy = 50;
            run.stats.corruption = 10;
            run.calendar.currentMonthIndex = 36;
            run.AdvanceMonth();

            Assert.IsFalse(ElectionRules.CanConvert(run, out string lockedReason));
            StringAssert.Contains("briefing", lockedReason.ToLowerInvariant());

            var blockedResult = ElectionRules.Convert(run);
            Assert.IsFalse(blockedResult.success);
            Assert.AreEqual(50, run.stats.economy);
            Assert.AreEqual(0, run.election.campaignFunds);

            // Desbloqueia após tutorial
            Assert.IsTrue(ElectionRules.UnlockConversion(run));
            Assert.IsTrue(ElectionRules.CanConvert(run, out _));

            var ok = ElectionRules.Convert(run);
            Assert.IsTrue(ok.success);
            Assert.AreEqual(49, run.stats.economy);
            Assert.AreEqual(11, run.stats.corruption);
            Assert.AreEqual(3, run.election.campaignFunds, "Padrão calibrado: 1% Eco -> +3 Fundos, +1% Corr (+2 líquido).");
            Assert.AreEqual(1, ok.economySpent);
            Assert.AreEqual(3, ok.fundsGained);
            Assert.AreEqual(1, ok.corruptionGained);
        }

        [Test]
        public void Conversion_RespectsEconomyFloor_AndCorruptionMaxGuard()
        {
            var run = new RunState(seed: 9);
            run.calendar.currentMonthIndex = 36;
            run.AdvanceMonth();
            ElectionRules.UnlockConversion(run);

            // Piso de Economia (10%)
            run.stats.economy = 10;
            Assert.IsFalse(ElectionRules.CanConvert(run, out string ecoReason));
            StringAssert.Contains("Economia", ecoReason);

            // Guarda de Corrupção máxima (99 + 1 = 100 causaria derrota imediata)
            run.stats.economy = 50;
            run.stats.corruption = 99;
            Assert.IsFalse(ElectionRules.CanConvert(run, out string corrReason));
            StringAssert.Contains("Corrupção", corrReason);

            // 98 + 1 = 99 ainda é permitido
            run.stats.corruption = 98;
            Assert.IsTrue(ElectionRules.CanConvert(run, out _));
        }

        [Test]
        public void Conversion_IsNotBlockedByPreventStatLossThisMonth()
        {
            var run = new RunState(seed: 11);
            run.calendar.currentMonthIndex = 36;
            run.AdvanceMonth();
            ElectionRules.UnlockConversion(run);
            run.preventStatLossThisMonth = true;
            run.stats.economy = 50;
            run.stats.corruption = 5;

            var res = ElectionRules.Convert(run);

            Assert.IsTrue(res.success);
            Assert.AreEqual(49, run.stats.economy, "Gasto voluntário de campanha não deve ser burlado por preventStatLossThisMonth.");
            Assert.AreEqual(6, run.stats.corruption);
            Assert.AreEqual(3, run.election.campaignFunds);
        }

        [Test]
        public void ApplyDebateResult_Awards20PerMd3Win_AndIsIdempotent()
        {
            var run = new RunState(seed: 5);
            run.calendar.currentMonthIndex = 36;
            run.AdvanceMonth();

            bool first = ElectionRules.ApplyDebateResult(run, new[] { true, false, true, true, false });
            Assert.IsTrue(first);
            Assert.IsTrue(run.election.debateCompleted);
            Assert.AreEqual(60, run.election.debatePerformance); // 3 * 20

            // Segunda chamada deve ser ignorada (idempotente)
            bool second = ElectionRules.ApplyDebateResult(run, new[] { true, true, true, true, true });
            Assert.IsFalse(second);
            Assert.AreEqual(60, run.election.debatePerformance);
        }

        [Test]
        public void FinalFormula_RequiresStrictlyGreaterThan180()
        {
            // Exatamente 180 -> Derrota Eleitoral
            var run180 = new RunState(seed: 1);
            run180.calendar.currentMonthIndex = 48;
            ElectionRules.TryStartCampaign(run180);
            run180.stats.popularApproval = 80;
            run180.stats.corruption = 20;
            run180.election.campaignFunds = 60;
            ElectionRules.ApplyDebateResult(run180, new[] { true, true, true, false, false }); // +60
            // 80 + 60 + 60 - 20 = 180
            Assert.AreEqual(180, ElectionRules.ComputeFinalScore(run180));

            run180.AdvanceMonth();
            Assert.AreEqual(ElectionOutcome.Defeated, run180.election.outcome);
            Assert.IsTrue(run180.termination.IsDefeat);
            StringAssert.Contains("Derrota Eleitoral", run180.termination.reason);

            // 181 -> Reeleito (Vitória)
            var run181 = new RunState(seed: 1);
            run181.calendar.currentMonthIndex = 48;
            ElectionRules.TryStartCampaign(run181);
            run181.stats.popularApproval = 81;
            run181.stats.corruption = 20;
            run181.election.campaignFunds = 60;
            ElectionRules.ApplyDebateResult(run181, new[] { true, true, true, false, false }); // +60
            // 81 + 60 + 60 - 20 = 181
            Assert.AreEqual(181, ElectionRules.ComputeFinalScore(run181));

            run181.AdvanceMonth();
            Assert.AreEqual(ElectionOutcome.Reelected, run181.election.outcome);
            Assert.IsTrue(run181.termination.IsVictory);
        }

        [Test]
        public void SecretOverrideQuest_OverridesElectionDefeat_WithSecretVictory()
        {
            var run = new RunState(seed: 10);
            run.electionBalance = ElectionBalance.CreateDefault();
            run.electionBalance.secretOverrideQuestIds.Add("quest_golpe_secreto");
            run.calendar.currentMonthIndex = 48;
            ElectionRules.TryStartCampaign(run);

            // Pontuação muito abaixo de 180
            run.stats.popularApproval = 20;
            run.stats.corruption = 40;
            run.election.campaignFunds = 0;

            // Completa a quest secreta
            var q = run.GetOrCreateQuestState("quest_golpe_secreto");
            q.isCompleted = true;

            run.AdvanceMonth();

            Assert.AreEqual(ElectionOutcome.SecretOverride, run.election.outcome);
            Assert.IsTrue(run.termination.IsVictory);

            // EndingEvaluator escolhe o final secreto prioritário
            var secretEnding = EndingDefinition.CreateRuntimeInstance("ending_secret_coup", "O Novo Regime", "Epílogo secreto.", victory: true, priority: 50);
            secretEnding.requiredElectionOutcome = ElectionOutcome.SecretOverride;
            secretEnding.requiredCompletedQuestId = "quest_golpe_secreto";

            var normalVictory = EndingDefinition.CreateRuntimeInstance("ending_reelected", "Reeleito", "Epílogo normal.", victory: true, priority: 10);
            normalVictory.requiredElectionOutcome = ElectionOutcome.Reelected;

            var chosen = EndingEvaluator.EvaluateEnding(run, new[] { normalVictory, secretEnding });
            Assert.IsNotNull(chosen);
            Assert.AreEqual("ending_secret_coup", chosen.id);
        }

        [Test]
        public void RunSaveData_RoundTripsElectionState()
        {
            var run = new RunState(seed: 77);
            run.calendar.currentMonthIndex = 36;
            run.AdvanceMonth();
            ElectionRules.UnlockConversion(run);
            ElectionRules.Convert(run);
            ElectionRules.Convert(run);
            ElectionRules.ApplyDebateResult(run, new[] { true, true, false, true, false });

            var deck = new DeckState();
            var save = RunSaveData.FromRuntime(run, deck);
            string json = UnityEngine.JsonUtility.ToJson(save);
            var deserialized = UnityEngine.JsonUtility.FromJson<RunSaveData>(json);

            var restoredRun = new RunState();
            deserialized.ApplyToRuntime(restoredRun, new DeckState());

            Assert.IsTrue(restoredRun.election.isActive);
            Assert.IsTrue(restoredRun.election.isConversionUnlocked);
            Assert.AreEqual(6, restoredRun.election.campaignFunds);
            Assert.AreEqual(run.election.rivalNpcId, restoredRun.election.rivalNpcId);
            Assert.IsTrue(restoredRun.election.debateCompleted);
            Assert.AreEqual(60, restoredRun.election.debatePerformance);
            Assert.AreEqual(new[] { true, true, false, true, false }, restoredRun.election.md3Results);
        }

        [Test]
        public void CampaignTutorialCard_InjectsAtMonth37_DoesNotAdvanceMonth_AndUnlocksConversion()
        {
            var tutCard = ElectionCampaignDefinition.CreateDefaultTutorialCard();
            var normalCard = CardDefinition.CreateRuntimeInstance(
                "card_regular", "Decreto Comum", "Descrição.",
                new ChoiceDefinition("Aprovar"), new ChoiceDefinition("Vetar"));

            var catalog = new Dictionary<string, CardDefinition>
            {
                { tutCard.id, tutCard },
                { normalCard.id, normalCard }
            };

            var sm = new RunStateMachine(seed: 33);
            sm.StartRun(new[] { normalCard.id }, seed: 33);
            sm.RunState.calendar.currentMonthIndex = 36;

            // Completa mês 36 -> entra no mês 37 e injeta carta-tutorial
            Assert.IsTrue(sm.DrawAndPresentProposal(catalog));
            sm.SubmitChoice(0);
            sm.CompleteTurnAndAdvance();

            Assert.AreEqual(37, sm.RunState.calendar.currentMonthIndex);
            Assert.IsTrue(sm.RunState.election.isActive);
            Assert.IsFalse(sm.RunState.election.isConversionUnlocked);

            // Próxima carta puxada deve ser o tutorial da campanha
            Assert.IsTrue(sm.DrawAndPresentProposal(catalog));
            Assert.AreEqual(tutCard.id, sm.CurrentCard.id);

            sm.SubmitChoice(0);
            Assert.IsTrue(sm.RunState.election.isConversionUnlocked, "Resolver carta-tutorial deve liberar a conversão.");

            sm.CompleteTurnAndAdvance();
            Assert.AreEqual(37, sm.RunState.calendar.currentMonthIndex, "Carta-tutorial da campanha não deve avançar o mês.");
            Assert.IsTrue(sm.DeckState.removedCardIds.Contains(tutCard.id), "Carta-tutorial deve ser removida após uso.");
        }

        [Test]
        public void BalanceSimulation_DefaultFormula_ProducesPlayableReelectionRate()
        {
            // Simula 200 runs sintéticas no ano 4 cobrindo faixas típicas de Popularidade (45..95),
            // Economia disponível para conversão (20..85), Corrupção base (5..45) e Debate (0..5 MD3).
            var rng = new Random(2029);
            int totalRuns = 200;
            int wins = 0;

            for (int i = 0; i < totalRuns; i++)
            {
                var run = new RunState(seed: 1000 + i);
                run.stats.popularApproval = rng.Next(45, 96);
                run.stats.economy = rng.Next(25, 86);
                run.stats.corruption = rng.Next(5, 41);
                run.calendar.currentMonthIndex = 48;

                ElectionRules.TryStartCampaign(run);
                ElectionRules.UnlockConversion(run);

                // Jogador converte entre 10 e 35 pontos de economia se puder
                int desiredConversions = rng.Next(10, 36);
                for (int c = 0; c < desiredConversions; c++)
                {
                    if (!ElectionRules.Convert(run).success) break;
                }

                // Desempenho no debate: 0 a 5 MD3 vencidas
                int md3Wins = rng.Next(0, 6);
                var results = new bool[5];
                for (int r = 0; r < md3Wins; r++) results[r] = true;
                ElectionRules.ApplyDebateResult(run, results);

                if (ElectionRules.ResolveElection(run) == ElectionOutcome.Reelected)
                {
                    wins++;
                }
            }

            double winRate = (double)wins / totalRuns;
            Assert.Greater(winRate, 0.15, $"Taxa de reeleição muito baixa ({winRate:P1}): meta 180 estaria inatingível.");
            Assert.Less(winRate, 0.90, $"Taxa de reeleição muito alta ({winRate:P1}): meta 180 estaria trivial.");
        }
    }
}
