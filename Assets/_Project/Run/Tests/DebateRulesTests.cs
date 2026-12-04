using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using NUnit.Framework;

namespace Mandato.Run.Tests
{
    [TestFixture]
    public class DebateRulesTests
    {
        [Test]
        public void ResolveDuel_FollowsRockPaperScissorsTriangle()
        {
            // Atacar > Manipular > Defender > Atacar
            Assert.AreEqual(DebateDuelOutcome.PlayerWin, DebateRules.ResolveDuel(DebateAction.Attack, DebateAction.Manipulate));
            Assert.AreEqual(DebateDuelOutcome.PlayerWin, DebateRules.ResolveDuel(DebateAction.Manipulate, DebateAction.Defend));
            Assert.AreEqual(DebateDuelOutcome.PlayerWin, DebateRules.ResolveDuel(DebateAction.Defend, DebateAction.Attack));

            // Derrotas inversas
            Assert.AreEqual(DebateDuelOutcome.RivalWin, DebateRules.ResolveDuel(DebateAction.Manipulate, DebateAction.Attack));
            Assert.AreEqual(DebateDuelOutcome.RivalWin, DebateRules.ResolveDuel(DebateAction.Defend, DebateAction.Manipulate));
            Assert.AreEqual(DebateDuelOutcome.RivalWin, DebateRules.ResolveDuel(DebateAction.Attack, DebateAction.Defend));

            // Empates
            Assert.AreEqual(DebateDuelOutcome.Tie, DebateRules.ResolveDuel(DebateAction.Attack, DebateAction.Attack));
            Assert.AreEqual(DebateDuelOutcome.Tie, DebateRules.ResolveDuel(DebateAction.Defend, DebateAction.Defend));
            Assert.AreEqual(DebateDuelOutcome.Tie, DebateRules.ResolveDuel(DebateAction.Manipulate, DebateAction.Manipulate));
        }

        [Test]
        public void ComputeProbabilities_AlwaysSumsTo100_AndAdaptsToRepeatedPlayerAction()
        {
            var rival = new DebateRivalConfig
            {
                npcId = "rival_test",
                baseAttackWeight = 34,
                baseDefendWeight = 33,
                baseManipulateWeight = 33,
                adaptiveness = 0.8f
            };

            var initial = DebateRules.ComputeProbabilities(rival, Array.Empty<DebateAction>());
            Assert.AreEqual(100, initial.Total);

            // Se o jogador spammar Atacar, o rival aumenta Defender (counter de Atacar)
            var history = new List<DebateAction>
            {
                DebateAction.Attack, DebateAction.Attack, DebateAction.Attack, DebateAction.Attack
            };
            var adapted = DebateRules.ComputeProbabilities(rival, history);
            Assert.AreEqual(100, adapted.Total);
            Assert.Greater(adapted.defendPercent, initial.defendPercent, "IA adaptativa deve elevar o counter (Defender) contra spam de Atacar.");
        }

        [Test]
        public void RevealTiers_MapRelationToExpectedVisibilityLevels()
        {
            var tiers = ElectionBalance.CreateDefault().revealTiers;
            var probs = new DebateActionProbabilities(52, 31, 17);

            // <= -34: Oculto
            var hidden = DebateRules.BuildRevealedProbabilities(probs, -50, tiers);
            Assert.AreEqual(DebateRevealLevel.Hidden, hidden.revealLevel);
            Assert.AreEqual("???", hidden.FormatForAction(DebateAction.Attack));

            // -33 a 19: Apenas ação mais provável
            var topOnly = DebateRules.BuildRevealedProbabilities(probs, 0, tiers);
            Assert.AreEqual(DebateRevealLevel.TopActionOnly, topOnly.revealLevel);
            Assert.AreEqual(DebateAction.Attack, topOnly.topAction);
            Assert.AreEqual("PROVÁVEL", topOnly.FormatForAction(DebateAction.Attack));
            Assert.AreEqual("---", topOnly.FormatForAction(DebateAction.Defend));

            // 20 a 59: Arredondadas a múltiplos de 10 somando 100
            var rounded = DebateRules.BuildRevealedProbabilities(probs, 40, tiers);
            Assert.AreEqual(DebateRevealLevel.RoundedPercentages, rounded.revealLevel);
            Assert.AreEqual(100, rounded.attackPercent + rounded.defendPercent + rounded.manipulatePercent);
            Assert.AreEqual(0, rounded.attackPercent % 10);
            Assert.AreEqual(0, rounded.defendPercent % 10);
            Assert.AreEqual(0, rounded.manipulatePercent % 10);

            // >= 60: Exatas
            var exact = DebateRules.BuildRevealedProbabilities(probs, 75, tiers);
            Assert.AreEqual(DebateRevealLevel.ExactPercentages, exact.revealLevel);
            Assert.AreEqual(52, exact.attackPercent);
            Assert.AreEqual(31, exact.defendPercent);
            Assert.AreEqual(17, exact.manipulatePercent);
            Assert.AreEqual("52%", exact.FormatForAction(DebateAction.Attack));
        }

        [Test]
        public void DebateSession_TieCap_CountsMd3AsLostAfterMaxDuels()
        {
            // Rival 100% Attack -> se o jogador escolher Attack sempre, empata todos os duelos até atingir maxDuelsPerMd3 (7)
            var alwaysAttackRival = new DebateRivalConfig
            {
                npcId = "rival_atk",
                baseAttackWeight = 100,
                baseDefendWeight = 0,
                baseManipulateWeight = 0,
                adaptiveness = 0f
            };

            var session = new DebateSession(alwaysAttackRival, rivalRelation: 80, seed: 99, md3Count: 1, maxDuelsPerMd3: 7);

            DebateDuelReport last = null;
            for (int i = 0; i < 7; i++)
            {
                last = session.SubmitPlayerAction(DebateAction.Attack);
                Assert.AreEqual(DebateDuelOutcome.Tie, last.duelOutcome);
                if (i < 6)
                {
                    Assert.IsFalse(last.md3JustFinished, $"Duelo {i + 1} não deveria encerrar a MD3 antes do teto.");
                }
            }

            Assert.IsNotNull(last);
            Assert.IsTrue(last.md3JustFinished);
            Assert.IsTrue(last.md3TimedOutByTieLimit);
            Assert.IsFalse(last.md3PlayerWon, "Estourar o teto de empates deve contar como MD3 perdida.");
            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual(0, session.Md3WinsCount);
        }

        [Test]
        public void DebateSession_Completes5IndependentMd3Rounds_DeterministicallyBySeed()
        {
            var rival = ElectionBalance.CreateDefault().rivals[0];
            var s1 = new DebateSession(rival, rivalRelation: 70, seed: 2029, md3Count: 5);
            var s2 = new DebateSession(rival, rivalRelation: 70, seed: 2029, md3Count: 5);

            var seq = new[] { DebateAction.Attack, DebateAction.Defend, DebateAction.Manipulate };
            int step = 0;

            while (!s1.IsFinished && step < 100)
            {
                var action = seq[step % seq.Length];
                var r1 = s1.SubmitPlayerAction(action);
                var r2 = s2.SubmitPlayerAction(action);

                Assert.AreEqual(r1.rivalAction, r2.rivalAction, "Mesma seed deve produzir exatamente a mesma jogada do rival.");
                Assert.AreEqual(r1.duelOutcome, r2.duelOutcome);
                Assert.AreEqual(r1.probabilitiesUsed.attackPercent, r2.probabilitiesUsed.attackPercent);
                step++;
            }

            Assert.IsTrue(s1.IsFinished);
            Assert.IsTrue(s2.IsFinished);
            Assert.AreEqual(s1.GetMd3ResultsCopy(), s2.GetMd3ResultsCopy());
        }

        [Test]
        public void DebateSession_PlayerAlwaysCountering100PercentRival_WinsAll5Md3()
        {
            var alwaysAttack = new DebateRivalConfig
            {
                npcId = "rival_predictable",
                baseAttackWeight = 100,
                baseDefendWeight = 0,
                baseManipulateWeight = 0,
                adaptiveness = 0f
            };

            var session = new DebateSession(alwaysAttack, rivalRelation: 100, seed: 7, md3Count: 5);
            int guard = 0;
            while (!session.IsFinished && guard < 50)
            {
                // Defend vence Attack: 2 vitórias por MD3 * 5 = 10 duelos
                session.SubmitPlayerAction(DebateAction.Defend);
                guard++;
            }

            Assert.AreEqual(10, guard);
            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual(5, session.Md3WinsCount);
            Assert.AreEqual(new[] { true, true, true, true, true }, session.GetMd3ResultsCopy());
        }
    }
}
