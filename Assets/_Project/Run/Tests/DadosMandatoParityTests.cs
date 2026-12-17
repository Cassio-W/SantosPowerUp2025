using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using NUnit.Framework;

namespace Mandato.Run.Tests
{
    public class DadosMandatoParityTests
    {
        [Test]
        public void VigiarEPunir_ConvertsHalfOfPopularityLossIntoRelationsGain()
        {
            var run = new RunState();
            var perk = PerkDefinition.CreateRuntimeInstance("VigiarEPunir", "Vigiar e Punir", "");
            perk.popularityLossToRelationsGainRatio = 0.50f;
            var perkCatalog = new Dictionary<string, PerkDefinition> { { perk.id, perk } };

            run.GrantPerk("VigiarEPunir", 0, perkCatalog);
            run.ApplyStatImpacts(new StatBlock(0, 0, -20, 0, 0), false, perkCatalog);

            Assert.AreEqual(30, run.stats.popularApproval);
            Assert.AreEqual(60, run.stats.internationalRelations);
        }

        [Test]
        public void Discursar_PreventsPopularityLossForTwoMonths_AndPersistsInSaveData()
        {
            var run = new RunState();
            var deck = new DeckState();
            var action = FlipPhoneActionDefinition.CreateRuntimeInstance(
                "action_pronunciamento_nacional",
                "Discursar",
                "Perda de Popularidade evitada por 2 meses.",
                FlipPhoneCooldownType.Turns,
                cooldownTurns: 6,
                unlockByDefault: true);
            action.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 0, 0, 5)));
            action.effects.Add(FlipPhoneEffect.CreatePreventPopularityLoss(2));

            var report = FlipPhoneResolver.ResolveUse(run, deck, action);

            Assert.IsTrue(report.success);
            Assert.AreEqual(5, run.stats.corruption);
            Assert.AreEqual(2, run.preventPopularityLossMonthsRemaining);

            // Mês 1: perda de popularidade bloqueada, mas ganho permitido e outros atributos caem normalmente
            run.ApplyStatImpacts(new StatBlock(0, 0, -20, -10, 0));
            Assert.AreEqual(50, run.stats.popularApproval);
            Assert.AreEqual(40, run.stats.economy);

            // Salva e restaura mantendo preventPopularityLossMonthsRemaining
            var save = RunSaveData.FromRuntime(run, deck);
            var restoredRun = new RunState();
            var restoredDeck = new DeckState();
            save.ApplyToRuntime(restoredRun, restoredDeck);
            Assert.AreEqual(2, restoredRun.preventPopularityLossMonthsRemaining);

            // Avança 1 mês -> ainda resta 1 mês
            restoredRun.AdvanceMonth();
            Assert.AreEqual(1, restoredRun.preventPopularityLossMonthsRemaining);
            restoredRun.ApplyStatImpacts(new StatBlock(0, 0, -15, 0, 0));
            Assert.AreEqual(50, restoredRun.stats.popularApproval);

            // Avança 2º mês -> efeito expira
            restoredRun.AdvanceMonth();
            Assert.AreEqual(0, restoredRun.preventPopularityLossMonthsRemaining);
            restoredRun.ApplyStatImpacts(new StatBlock(0, 0, -15, 0, 0));
            Assert.AreEqual(35, restoredRun.stats.popularApproval);
        }

        [Test]
        public void CortinaDeFumaca_Applies15Corruption_AndDismissesProposal()
        {
            var run = new RunState();
            var deck = new DeckState();
            var card = CardDefinition.CreateRuntimeInstance(
                "card_test",
                "Proposta",
                "",
                new ChoiceDefinition("Aprovar"),
                new ChoiceDefinition("Rejeitar"));
            var action = FlipPhoneActionDefinition.CreateRuntimeInstance(
                "action_engavetar_proposta",
                "Cortina de Fumaça",
                "",
                FlipPhoneCooldownType.SingleUse,
                unlockByDefault: true);
            action.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 0, 0, 15)));
            action.effects.Add(FlipPhoneEffect.CreateDismissProposal());

            var report = FlipPhoneResolver.ResolveUse(run, deck, action, currentCard: card);

            Assert.IsTrue(report.success);
            Assert.IsTrue(report.dismissedCurrentProposal);
            Assert.AreEqual(15, run.stats.corruption);
        }

        [Test]
        public void ReservaFlorestal_WithoutEmergencyRescue_DoesNotRescueZeroClimate()
        {
            var run = new RunState();
            var perk = PerkDefinition.CreateRuntimeInstance("ReservaFlorestal", "Reserva Florestal Amazônica", "");
            perk.isEmergencyRescue = false;
            perk.maxStatBonuses = new StatBlock(30, 0, 0, 0, 0);
            var perkCatalog = new Dictionary<string, PerkDefinition> { { perk.id, perk } };

            run.GrantPerk("ReservaFlorestal", 0, perkCatalog);
            Assert.AreEqual(130, run.stats.GetMax(StatId.ClimaticChanges));

            run.ApplyStatDelta(StatId.ClimaticChanges, -50, perkCatalog);
            var rescued = run.CheckAndApplyEmergencyRescue(perkCatalog);

            Assert.IsEmpty(rescued);
            Assert.AreEqual(0, run.stats.climaticChanges);
            Assert.IsTrue(run.termination.IsDefeat);
        }

        [Test]
        public void PoliticalAxis_Ditadura_GrantsPopularImmunityOnlyWhenRelationsAtLeast50()
        {
            var run = new RunState();
            run.politicalAxis = new PoliticalAxis(0, 4, locked: true);
            Assert.AreEqual(PoliticalIdeology.Ditadura, run.politicalAxis.ActiveEffectiveIdeology);

            run.stats.internationalRelations = 50;
            run.ApplyStatDelta(StatId.PopularApproval, -50);
            Assert.AreEqual(0, run.stats.popularApproval);
            Assert.IsTrue(run.termination.IsOngoing);

            run.ApplyStatDelta(StatId.InternationalRelations, -1);
            Assert.IsTrue(run.termination.IsDefeat);
        }

        [Test]
        public void PoliticalAxis_Libertarianismo_LinksEconomyAndRelations()
        {
            var run = new RunState();
            run.politicalAxis = new PoliticalAxis(2, -4, locked: true);
            Assert.AreEqual(PoliticalIdeology.Libertarianismo, run.politicalAxis.ActiveEffectiveIdeology);

            run.ApplyStatImpacts(new StatBlock(0, 0, 0, 12, 0));
            Assert.AreEqual(62, run.stats.economy);
            Assert.AreEqual(62, run.stats.internationalRelations);

            run.ApplyStatImpacts(new StatBlock(0, -10, 0, 0, 0));
            Assert.AreEqual(52, run.stats.economy);
            Assert.AreEqual(52, run.stats.internationalRelations);
        }

        [Test]
        public void PoliticalAxis_Socialismo_Grants5PopularityOnEconomyOrRelationsLoss()
        {
            var run = new RunState();
            run.politicalAxis = new PoliticalAxis(-4, 0, locked: true);
            Assert.AreEqual(PoliticalIdeology.Socialismo, run.politicalAxis.ActiveEffectiveIdeology);

            run.ApplyStatImpacts(new StatBlock(0, 0, 0, -10, 0));
            Assert.AreEqual(40, run.stats.economy);
            Assert.AreEqual(55, run.stats.popularApproval);
        }

        [Test]
        public void PoliticalAxis_Tradicionalismo_CapsMonthlyDeltaAt20PerStat()
        {
            var run = new RunState();
            run.politicalAxis = new PoliticalAxis(4, 0, locked: true);
            Assert.AreEqual(PoliticalIdeology.Tradicionalismo, run.politicalAxis.ActiveEffectiveIdeology);

            run.ApplyStatImpacts(new StatBlock(0, 0, 15, -15, 0));
            run.ApplyStatImpacts(new StatBlock(0, 0, 15, -15, 0));

            Assert.AreEqual(70, run.stats.popularApproval);
            Assert.AreEqual(30, run.stats.economy);

            run.AdvanceMonth();
            run.ApplyStatImpacts(new StatBlock(0, 0, 10, 0, 0));
            Assert.AreEqual(80, run.stats.popularApproval);
        }

        [Test]
        public void PoliticalAxis_Ambientalismo_SharesClimateGainAndReducesRelationsGain_OriginIsNone()
        {
            var origin = new PoliticalAxis(0, 0);
            Assert.AreEqual(PoliticalIdeology.None, origin.ActiveIdeology);

            var run = new RunState(seed: 42);
            run.politicalAxis = new PoliticalAxis(-1, -1, locked: true);
            Assert.AreEqual(PoliticalIdeology.Ambientalismo, run.politicalAxis.ActiveEffectiveIdeology);

            run.ApplyStatImpacts(new StatBlock(20, 20, 0, 0, 0));

            // Relações ganha 75% de 20 = 15 (mais possível +5 aleatório se sorteou Relações)
            int totalOtherGain = (run.stats.economy - 50) + (run.stats.popularApproval - 50) + (run.stats.internationalRelations - 50);
            Assert.AreEqual(70, run.stats.climaticChanges);
            Assert.AreEqual(15 + 5, totalOtherGain);
        }

        [Test]
        public void EliasCordeiro_StartsWithPerseguicaoPolitica_AndAppliesMonthlyWear()
        {
            var elias = CharacterDefinition.CreateRuntimeInstance(
                "8",
                "Dr. Elias Cordeiro",
                stats: new StatBlock(80, 80, 80, 80, 0),
                polX: 1,
                polY: 1);
            elias.startingEventIds.Add("PerseguicaoPolitica");

            var run = new RunState();
            CharacterApplicator.Apply(elias, run);

            Assert.IsTrue(run.activeEvents.Exists(e => e.eventId == "PerseguicaoPolitica"));
            var report = run.AdvanceMonth();

            Assert.IsTrue(report.activeEventIdsApplied.Contains("PerseguicaoPolitica"));
            Assert.AreEqual(78, run.stats.popularApproval);
            Assert.AreEqual(78, run.stats.internationalRelations);
            Assert.AreEqual(1, run.stats.corruption);
        }

        [Test]
        public void PoliticalAxis_LocksAutomatically_WhenEnteringYear3_Month25()
        {
            var run = new RunState();
            run.calendar.currentMonthIndex = 23;

            // Mês 23 -> 24: ainda Ano 2, eixo permanece destravado e pode se mover
            run.AdvanceMonth();
            Assert.AreEqual(24, run.calendar.currentMonthIndex);
            Assert.IsFalse(run.politicalAxis.isLocked);
            run.ApplyPoliticalDelta(1, -1);
            Assert.AreEqual(1, run.politicalAxis.x);
            Assert.AreEqual(-1, run.politicalAxis.y);

            // Mês 24 -> 25 (Ano 3): eixo trava automaticamente
            run.AdvanceMonth();
            Assert.AreEqual(25, run.calendar.currentMonthIndex);
            Assert.IsTrue(run.politicalAxis.isLocked);
            run.ApplyPoliticalDelta(3, 3);
            Assert.AreEqual(1, run.politicalAxis.x);
            Assert.AreEqual(-1, run.politicalAxis.y);

            // Também deve travar no mês 25 durante período congelado (Feriadão Prolongado)
            var frozenRun = new RunState();
            frozenRun.calendar.currentMonthIndex = 24;
            frozenRun.freezeMonthsRemaining = 1;
            frozenRun.AdvanceMonth();
            Assert.AreEqual(25, frozenRun.calendar.currentMonthIndex);
            Assert.IsTrue(frozenRun.politicalAxis.isLocked);
        }

        [Test]
        public void PoliticalAxis_EffectsDoNotApply_BeforeLock_AndActivateWhenLockedInYear3()
        {
            // Libertarianismo destravado no Ano 2 não espelha Economia -> Relações
            var runLib = new RunState();
            runLib.calendar.currentMonthIndex = 24;
            runLib.politicalAxis = new PoliticalAxis(2, -4, locked: false);
            Assert.IsFalse(runLib.politicalAxis.HasActiveIdeologyEffect);
            runLib.ApplyStatImpacts(new StatBlock(0, 0, 0, 10, 0));
            Assert.AreEqual(60, runLib.stats.economy);
            Assert.AreEqual(50, runLib.stats.internationalRelations);

            // Ao virar para o Ano 3 (mês 25), o eixo trava e o efeito passa a funcionar
            runLib.AdvanceMonth();
            Assert.IsTrue(runLib.politicalAxis.isLocked);
            Assert.IsTrue(runLib.politicalAxis.HasActiveIdeologyEffect);
            Assert.AreEqual("LIB", runLib.politicalAxis.ActiveIdeologyShortCode);
            runLib.ApplyStatImpacts(new StatBlock(0, 0, 0, 10, 0));
            Assert.AreEqual(70, runLib.stats.economy);
            Assert.AreEqual(60, runLib.stats.internationalRelations);

            // Socialismo destravado não concede +5 Popularidade
            var runSoc = new RunState();
            runSoc.politicalAxis = new PoliticalAxis(-4, 0, locked: false);
            runSoc.ApplyStatImpacts(new StatBlock(0, 0, 0, -10, 0));
            Assert.AreEqual(50, runSoc.stats.popularApproval);

            // Tradicionalismo destravado não limita variação mensal a 20
            var runTrad = new RunState();
            runTrad.politicalAxis = new PoliticalAxis(4, 0, locked: false);
            runTrad.ApplyStatImpacts(new StatBlock(0, 0, 30, 0, 0));
            Assert.AreEqual(80, runTrad.stats.popularApproval);

            // Ambientalismo destravado não compartilha Clima nem reduz Relações
            var runAmb = new RunState(seed: 42);
            runAmb.politicalAxis = new PoliticalAxis(-1, -1, locked: false);
            runAmb.ApplyStatImpacts(new StatBlock(20, 20, 0, 0, 0));
            Assert.AreEqual(70, runAmb.stats.climaticChanges);
            Assert.AreEqual(70, runAmb.stats.internationalRelations);
            Assert.AreEqual(50, runAmb.stats.economy);
            Assert.AreEqual(50, runAmb.stats.popularApproval);

            // Ditadura destravada não dá Imunidade Populacional
            var runDit = new RunState();
            runDit.politicalAxis = new PoliticalAxis(0, 4, locked: false);
            runDit.stats.internationalRelations = 80;
            runDit.ApplyStatDelta(StatId.PopularApproval, -50);
            Assert.IsTrue(runDit.termination.IsDefeat);
        }
    }
}
