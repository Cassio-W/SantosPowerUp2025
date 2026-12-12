using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using NUnit.Framework;

namespace Mandato.Run.Tests
{
    public class NarrativeAndModifierTests
    {
        [Test]
        public void NpcRunState_ModifiesRelationAndTracksInteractions()
        {
            var run = new RunState();
            var npcState = run.GetOrCreateNpcState("npc_claudio");

            Assert.AreEqual(0, npcState.relationScore);
            Assert.IsFalse(npcState.isMet);

            npcState.RecordInteraction();
            npcState.ModifyRelation(30);

            Assert.IsTrue(npcState.isMet);
            Assert.AreEqual(1, npcState.interactionCount);
            Assert.AreEqual(30, npcState.relationScore);

            // Testa limites [-100..100]
            npcState.ModifyRelation(150);
            Assert.AreEqual(100, npcState.relationScore);
        }

        [Test]
        public void QuestRunState_AdvancesStepsUntilCompletion()
        {
            var quest = QuestDefinition.CreateRuntimeInstance("quest_previdencia", "npc_claudio", "Reforma da Previdência");
            quest.steps.Add(new QuestStepDefinition { stepIndex = 0, triggerCardId = "card_1" });
            quest.steps.Add(new QuestStepDefinition { stepIndex = 1, triggerCardId = "card_2" });

            var run = new RunState();
            var questState = run.GetOrCreateQuestState(quest.id);

            Assert.AreEqual(0, questState.currentStepIndex);
            Assert.IsFalse(questState.isCompleted);

            // Avança etapa 1
            questState.AdvanceStep(quest);
            Assert.AreEqual(1, questState.currentStepIndex);
            Assert.IsFalse(questState.isCompleted);

            // Avança etapa 2 (conclusão)
            questState.AdvanceStep(quest);
            Assert.AreEqual(2, questState.currentStepIndex);
            Assert.IsTrue(questState.isCompleted);
        }

        [Test]
        public void DecisionResolver_UpdatesNpcRelation_AndAdvancesQuest()
        {
            var runState = new RunState();
            var card1 = CardDefinition.CreateRuntimeInstance("card_step_1", "Proposta 1", "", new ChoiceDefinition("Aprovar"), new ChoiceDefinition("Rejeitar"), npcId: "npc_senador");
            var card2 = CardDefinition.CreateRuntimeInstance("card_step_2", "Proposta 2", "", new ChoiceDefinition("Aprovar"), new ChoiceDefinition("Rejeitar"), npcId: "npc_senador");

            var quest = QuestDefinition.CreateRuntimeInstance("quest_senado", "npc_senador", "Acordo do Senado");
            quest.rewardPerkId = "perk_apoio_senado";
            quest.steps.Add(new QuestStepDefinition { stepIndex = 0, triggerCardId = "card_step_1", requiredChoiceIndex = 0 });
            quest.steps.Add(new QuestStepDefinition { stepIndex = 1, triggerCardId = "card_step_2", requiredChoiceIndex = 0 });

            var questCatalog = new Dictionary<string, QuestDefinition> { { quest.id, quest } };

            // Decisão 1: Aprova (choiceIndex = 0)
            var report1 = DecisionResolver.Resolve(runState, null, card1, 0, questCatalog);

            Assert.AreEqual("npc_senador", report1.npcId);
            Assert.AreEqual(5, report1.npcRelationAfter);
            Assert.AreEqual(1, runState.GetOrCreateNpcState("npc_senador").interactionCount);
            Assert.IsTrue(report1.advancedQuestIds.Contains("quest_senado"));
            Assert.IsFalse(runState.IsQuestCompleted("quest_senado"));

            // Decisão 2: Aprova etapa 2 (conclusão da quest)
            var report2 = DecisionResolver.Resolve(runState, null, card2, 0, questCatalog);

            Assert.AreEqual(10, report2.npcRelationAfter);
            Assert.IsTrue(report2.completedQuestIds.Contains("quest_senado"));
            Assert.IsTrue(report2.grantedRewardPerkIds.Contains("perk_apoio_senado"));
            Assert.IsTrue(runState.IsQuestCompleted("quest_senado"));
            Assert.IsTrue(runState.activePerkIds.Contains("perk_apoio_senado"));
        }

        [Test]
        public void CardCondition_FiltersByNpcRelation_AndQuestState()
        {
            var runState = new RunState();
            var conditionNpc = new CardCondition
            {
                checkNpcRelation = true,
                targetNpcId = "npc_governador",
                minNpcRelation = 20
            };

            var conditionQuest = new CardCondition
            {
                requiredQuestId = "quest_metro",
                requireQuestCompleted = true
            };

            // Sem atingir requisitos
            Assert.IsFalse(conditionNpc.IsMet(runState.stats, 1, null, null, id => runState.GetNpcRelation(id), id => runState.GetQuestState(id)));
            Assert.IsFalse(conditionQuest.IsMet(runState.stats, 1, null, null, id => runState.GetNpcRelation(id), id => runState.GetQuestState(id)));

            // Atende relação
            runState.GetOrCreateNpcState("npc_governador").ModifyRelation(30);
            Assert.IsTrue(conditionNpc.IsMet(runState.stats, 1, null, null, id => runState.GetNpcRelation(id), id => runState.GetQuestState(id)));

            // Conclui quest
            var quest = runState.GetOrCreateQuestState("quest_metro");
            quest.isCompleted = true;
            Assert.IsTrue(conditionQuest.IsMet(runState.stats, 1, null, null, id => runState.GetNpcRelation(id), id => runState.GetQuestState(id)));
        }

        [Test]
        public void CardCondition_FiltersByPoliticalAxis()
        {
            var axis = new PoliticalAxis(-6, 4); // Esquerda Autoritária
            var condition = new CardCondition
            {
                requiredPoliticalQuadrant = "Esquerda Autoritária"
            };

            Assert.IsTrue(condition.IsMet(null, 1, null, politicalAxis: axis));

            axis.Unlock();
            axis.ApplyDelta(12, 0); // Vira Direita Autoritária
            Assert.IsFalse(condition.IsMet(null, 1, null, politicalAxis: axis));
        }

        [Test]
        public void QuestCompletion_GrantsRewardAction_AndWrongChoice_FailsQuest()
        {
            var runState = new RunState();
            var card1 = CardDefinition.CreateRuntimeInstance("q_c1", "Etapa 1", "", new ChoiceDefinition("Aceitar"), new ChoiceDefinition("Recusar"));
            var card2 = CardDefinition.CreateRuntimeInstance("q_c2", "Etapa 2", "", new ChoiceDefinition("Aceitar"), new ChoiceDefinition("Recusar"));
            card2.conditions.Add(new CardCondition { requiredQuestId = "quest_acao", requiredQuestStepIndex = 1 });

            var quest = QuestDefinition.CreateRuntimeInstance("quest_acao", "", "Quest Ação");
            quest.rewardActionId = "action_emenda_pix";
            quest.steps.Add(new QuestStepDefinition { stepIndex = 0, triggerCardId = "q_c1", requiredChoiceIndex = 0 });
            quest.steps.Add(new QuestStepDefinition { stepIndex = 1, triggerCardId = "q_c2", requiredChoiceIndex = 1 });
            var questCatalog = new Dictionary<string, QuestDefinition> { { quest.id, quest } };

            // Etapa 1 aceita -> avança
            var r1 = DecisionResolver.Resolve(runState, null, card1, 0, questCatalog);
            Assert.IsTrue(r1.advancedQuestIds.Contains(quest.id));
            Assert.IsTrue(card2.AreConditionsMet(runState.stats, 1, getQuestState: id => runState.GetQuestState(id)));

            // Etapa 2 recusada -> conclui e desbloqueia ação
            var r2 = DecisionResolver.Resolve(runState, null, card2, 1, questCatalog);
            Assert.IsTrue(r2.completedQuestIds.Contains(quest.id));
            Assert.IsTrue(r2.grantedRewardActionIds.Contains("action_emenda_pix"));
            Assert.IsTrue(runState.IsActionUnlocked("action_emenda_pix"));

            // Testa falha em outra run ao escolher opção errada
            var failRun = new RunState();
            var rFail = DecisionResolver.Resolve(failRun, null, card1, 1, questCatalog);
            Assert.IsTrue(rFail.failedQuestIds.Contains(quest.id));
            Assert.IsTrue(failRun.GetQuestState(quest.id).failed);
            Assert.IsFalse(card2.AreConditionsMet(failRun.stats, 1, getQuestState: id => failRun.GetQuestState(id)));
        }

        [Test]
        public void NewQuestPerks_ApplyExpectedGameplayEffects()
        {
            // 1. Tesoura de Ouro (-25% perda de economia em respostas; -1 popularidade/mês)
            var tesoura = PerkDefinition.CreateRuntimeInstance("TesouraDeOuro", "Tesoura de Ouro", "", new StatBlock(0, 0, -1, 0, 0));
            tesoura.responseEconomyLossReduction = 0.25f;

            // 2. A Casa Sempre Ganha (+5 economia quando resposta aumenta corrupção)
            var casa = PerkDefinition.CreateRuntimeInstance("ACasaSempreGanha", "A Casa Sempre Ganha", "");
            casa.economyBonusOnCorruptionGain = 5;

            // 3. O Brasil Não Se Curvou (-30% perda de RI em propostas de líderes estrangeiros)
            var naoCurvou = PerkDefinition.CreateRuntimeInstance("OBrasilNaoSeCurvou", "O Brasil Não Se Curvou", "");
            naoCurvou.foreignLeaderRelationsLossReduction = 0.30f;

            // 4. Urna Abençoada (-50% perda de popularidade na campanha e +10 ao final)
            var urna = PerkDefinition.CreateRuntimeInstance("UrnaAbencoada", "Urna Abençoada", "");
            urna.campaignPopularityLossReduction = 0.50f;
            urna.campaignEndPopularityBonus = 10;

            var perkCatalog = new Dictionary<string, PerkDefinition>
            {
                [tesoura.id] = tesoura,
                [casa.id] = casa,
                [naoCurvou.id] = naoCurvou,
                [urna.id] = urna
            };

            var foreignNpc = NpcDefinition.CreateRuntimeInstance("lider_estrangeiro", "Líder Estrangeiro");
            foreignNpc.isForeignLeader = true;

            var run = new RunState();
            run.GrantPerk(tesoura.id, 0, perkCatalog);
            run.GrantPerk(casa.id, 0, perkCatalog);
            run.GrantPerk(naoCurvou.id, 0, perkCatalog);

            var card = CardDefinition.CreateRuntimeInstance(
                "card_test_perks", "Teste", "",
                new ChoiceDefinition("Aceitar", new StatBlock(0, -10, 0, -20, 10)),
                new ChoiceDefinition("Recusar"));
            card.npc = foreignNpc;

            int ecoBefore = run.stats.economy;
            int relBefore = run.stats.internationalRelations;
            DecisionResolver.Resolve(run, null, card, 0, perkCatalog: perkCatalog);

            // Economia: -20 * 0.75 = -15, +5 (corrupção > 0) = -10
            Assert.AreEqual(ecoBefore - 10, run.stats.economy);
            // Relações: -10 * 0.70 = -7
            Assert.AreEqual(relBefore - 7, run.stats.internationalRelations);

            // Mensal Tesoura de Ouro: -1 popularidade
            int popBeforeMonth = run.stats.popularApproval;
            run.AdvanceMonth(perkCatalog);
            Assert.AreEqual(popBeforeMonth - 1, run.stats.popularApproval);

            // Urna Abençoada durante campanha e apuração final
            var electionRun = new RunState();
            electionRun.GrantPerk(urna.id, 0, perkCatalog);
            ElectionRules.TryStartCampaign(electionRun);
            int campPopBefore = electionRun.stats.popularApproval;
            electionRun.ApplyStatDelta(StatId.PopularApproval, -20, perkCatalog);
            Assert.AreEqual(campPopBefore - 10, electionRun.stats.popularApproval);

            int beforeResolvePop = electionRun.stats.popularApproval;
            ElectionRules.ResolveElection(electionRun);
            Assert.AreEqual(beforeResolvePop + 10, electionRun.stats.popularApproval);
        }

        [Test]
        public void NewQuestConsumables_Emenda_Relatorio_Deepfake_Feriadao_WorkCorrectly()
        {
            var run = new RunState();
            var deck = new DeckState();

            // 1. Emenda Pix: +15 Eco, +15 Pop, +20 Corr
            var emenda = FlipPhoneActionDefinition.CreateRuntimeInstance("action_emenda_pix", "Emenda Pix", "", cooldownType: FlipPhoneCooldownType.SingleUse);
            emenda.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 15, 15, 20)));
            run.UnlockAction(emenda.id);
            int eco0 = run.stats.economy;
            int pop0 = run.stats.popularApproval;
            int cor0 = run.stats.corruption;
            var repEmenda = FlipPhoneResolver.ResolveUse(run, deck, emenda);
            Assert.IsTrue(repEmenda.success);
            Assert.AreEqual(eco0 + 15, run.stats.economy);
            Assert.AreEqual(pop0 + 15, run.stats.popularApproval);
            Assert.AreEqual(cor0 + 20, run.stats.corruption);

            // 2. Relatório Engavetado: respostas deste mês não alteram a Corrupção
            var relatorio = FlipPhoneActionDefinition.CreateRuntimeInstance("action_relatorio_engavetado", "Relatório", "", cooldownType: FlipPhoneCooldownType.SingleUse);
            relatorio.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 0, 0, 15)));
            relatorio.effects.Add(new FlipPhoneEffect { effectType = FlipPhoneEffectType.PreventCorruptionChange });
            run.UnlockAction(relatorio.id);
            var repRel = FlipPhoneResolver.ResolveUse(run, deck, relatorio);
            Assert.IsTrue(repRel.success);
            Assert.IsTrue(repRel.preventedCorruptionChange);

            int corBeforeCard = run.stats.corruption;
            var corruptCard = CardDefinition.CreateRuntimeInstance("c_corrupt", "Teste", "", new ChoiceDefinition("Sim", new StatBlock(0, 0, 0, 0, 25)), new ChoiceDefinition("Não"));
            DecisionResolver.Resolve(run, deck, corruptCard, 0);
            Assert.AreEqual(corBeforeCard, run.stats.corruption);

            // 3. Deepfake de Emergência: desfaz atributos da última resposta e aplica custo (35 corrupção)
            var prevEco = run.stats.economy;
            var ecoHitCard = CardDefinition.CreateRuntimeInstance("c_hit", "Hit", "", new ChoiceDefinition("Sim", new StatBlock(0, 0, -10, -20, 0)), new ChoiceDefinition("Não"));
            DecisionResolver.Resolve(run, deck, ecoHitCard, 0);
            Assert.AreEqual(prevEco - 20, run.stats.economy);

            var deepfake = FlipPhoneActionDefinition.CreateRuntimeInstance("action_deepfake_emergencia", "Deepfake", "", cooldownType: FlipPhoneCooldownType.SingleUse);
            deepfake.effects.Add(new FlipPhoneEffect { effectType = FlipPhoneEffectType.UndoLastDecisionStats });
            deepfake.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 0, 0, 35)));
            run.UnlockAction(deepfake.id);
            int corBeforeDeepfake = run.stats.corruption;
            var repDeep = FlipPhoneResolver.ResolveUse(run, deck, deepfake);
            Assert.IsTrue(repDeep.success);
            Assert.IsTrue(repDeep.undidLastDecisionStats);
            Assert.AreEqual(prevEco, run.stats.economy);
            Assert.AreEqual(corBeforeDeepfake + 35, run.stats.corruption);

            // 4. Feriadão Prolongado: 2 meses congelados sem alteração de atributos
            var feriadao = FlipPhoneActionDefinition.CreateRuntimeInstance("action_feriadao_prolongado", "Feriadão", "", cooldownType: FlipPhoneCooldownType.SingleUse);
            feriadao.effects.Add(FlipPhoneEffect.CreateStatImpact(new StatBlock(0, 0, 0, 0, 10)));
            feriadao.effects.Add(new FlipPhoneEffect { effectType = FlipPhoneEffectType.SkipProposalsFreezeStats, duration = 2 });
            run.UnlockAction(feriadao.id);
            var repFer = FlipPhoneResolver.ResolveUse(run, deck, feriadao, currentCard: ecoHitCard);
            Assert.IsTrue(repFer.success);
            Assert.IsTrue(repFer.dismissedCurrentProposal);
            Assert.AreEqual(2, repFer.skippedFrozenMonths);

            var frozenStats = run.stats.Clone();
            int monthBefore = run.calendar.currentMonthIndex;
            run.AdvanceMonth();
            run.AdvanceMonth();
            Assert.AreEqual(monthBefore + 2, run.calendar.currentMonthIndex);
            Assert.AreEqual(frozenStats.economy, run.stats.economy);
            Assert.AreEqual(frozenStats.popularApproval, run.stats.popularApproval);
            Assert.AreEqual(frozenStats.corruption, run.stats.corruption);
        }
    }
}
