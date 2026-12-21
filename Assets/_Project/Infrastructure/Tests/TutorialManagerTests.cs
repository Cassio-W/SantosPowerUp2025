using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Infrastructure;
using Mandato.Presentation;
using Mandato.Run;
using Mandato.UI;
using NUnit.Framework;
using UnityEngine;

namespace Mandato.Infrastructure.Tests
{
    [TestFixture]
    public class TutorialManagerTests
    {
        private GameObject speechGo;
        private GameObject paperGo;
        private GameObject decisionGo;
        private GameObject tutorialGo;

        private NpcSpeechBubblePresenter speechBubble;
        private PaperDocumentPresenter paperPresenter;
        private DecisionOverlayPresenter decisionOverlay;
        private TutorialManager tutorialManager;

        private RunCatalog catalog;
        private RunStateMachine stateMachine;

        private CardDefinition tutCard1;
        private CardDefinition tutCard2;
        private CardDefinition mainCard;

        [SetUp]
        public void SetUp()
        {
            speechGo = new GameObject("TestSpeechBubble");
            speechBubble = speechGo.AddComponent<NpcSpeechBubblePresenter>();

            paperGo = new GameObject("TestPaper");
            paperPresenter = paperGo.AddComponent<PaperDocumentPresenter>();

            decisionGo = new GameObject("TestDecision");
            decisionOverlay = decisionGo.AddComponent<DecisionOverlayPresenter>();

            tutorialGo = new GameObject("TestTutorialManager");
            tutorialManager = tutorialGo.AddComponent<TutorialManager>();

            tutCard1 = CardDefinition.CreateRuntimeInstance("tut_1", "Bem-vindo ao Mandato", "Explicação 1", new ChoiceDefinition("Continuar"), new ChoiceDefinition("Continuar"), isTutorial: true);
            tutCard2 = CardDefinition.CreateRuntimeInstance("tut_2", "Gerenciando Ministérios", "Explicação 2", new ChoiceDefinition("Continuar"), new ChoiceDefinition("Continuar"), isTutorial: true);
            mainCard = CardDefinition.CreateRuntimeInstance("main_1", "Primeiro Decreto", "Proposta Real", new ChoiceDefinition("Aceitar"), new ChoiceDefinition("Recusar"), isTutorial: false);

            catalog = new RunCatalog();
            catalog.Build(
                tutorialCards: new[] { tutCard1, tutCard2 },
                startingCards: new[] { mainCard },
                catalogCards: null,
                perksList: null,
                eventsList: null,
                questsList: null,
                endingsList: null,
                startingActionsList: null,
                playTutorial: true
            );

            stateMachine = new RunStateMachine(seed: 42);
            stateMachine.StartRun(catalog.MainDeckCardIds, 42, catalog.TutorialCardIds);

            tutorialManager.Initialize(stateMachine, catalog, speechBubble, paperPresenter, decisionOverlay);
        }

        [TearDown]
        public void TearDown()
        {
            if (speechGo != null) Object.DestroyImmediate(speechGo);
            if (paperGo != null) Object.DestroyImmediate(paperGo);
            if (decisionGo != null) Object.DestroyImmediate(decisionGo);
            if (tutorialGo != null) Object.DestroyImmediate(tutorialGo);
        }

        [Test]
        public void IsTutorialCard_CorrectlyIdentifiesTutorialCards()
        {
            Assert.IsTrue(tutorialManager.IsTutorialCard(tutCard1));
            Assert.IsTrue(tutorialManager.IsTutorialCard(tutCard2));
            Assert.IsFalse(tutorialManager.IsTutorialCard(mainCard));
        }

        [Test]
        public void HasRemainingTutorialCards_ReturnsTrueWhenTutorialCardsInQueue()
        {
            Assert.IsTrue(tutorialManager.HasRemainingTutorialCards());
        }

        [Test]
        public void PresentTutorialStep_ShowsSpeechBubble_AndDisablesPaperAndDecisionUI()
        {
            bool stepStartedInvoked = false;
            tutorialManager.OnTutorialStepStarted += (card, step) => stepStartedInvoked = true;
            tutorialManager.TutorialNpcName = "ASSESSOR CHEFE";

            tutorialManager.PresentTutorialStep(tutCard1);

            Assert.IsTrue(tutorialManager.IsTutorialActive);
            Assert.IsTrue(speechBubble.IsVisible);
            Assert.AreEqual("ASSESSOR CHEFE", speechBubble.CurrentSpeaker);
            Assert.AreEqual("Explicação 1", speechBubble.CurrentText);
            Assert.IsFalse(decisionOverlay.IsVisible);
            Assert.IsTrue(stepStartedInvoked);
        }

        [Test]
        public void HandleSpeechCompleted_AdvancesStep_AndSubmitsChoice()
        {
            tutorialManager.PresentTutorialStep(tutCard1);
            Assert.AreEqual(0, tutorialManager.CurrentStepIndex);

            // Simula clique no botão de avançar do balão de fala
            speechBubble.HandleAdvanceAction();

            Assert.AreEqual(1, tutorialManager.CurrentStepIndex);
        }

        [Test]
        public void StepConfigurations_CanBeConfiguredAndQueried()
        {
            tutorialManager.PlayTutorial = true;
            Assert.IsTrue(tutorialManager.PlayTutorial);

            var step0 = new TutorialStepConfig
            {
                card = tutCard1,
                npcAnimationState = "Talking",
                targetCameraFov = 45f,
                enableCameraEffect = true
            };
            tutorialManager.StepConfigurations.Add(step0);

            Assert.AreEqual(1, tutorialManager.StepConfigurations.Count);
            Assert.AreEqual(tutCard1, tutorialManager.StepConfigurations[0].card);
            Assert.AreEqual("Talking", tutorialManager.StepConfigurations[0].npcAnimationState);
            Assert.AreEqual(45f, tutorialManager.StepConfigurations[0].targetCameraFov);
            Assert.IsTrue(tutorialManager.StepConfigurations[0].enableCameraEffect);

            var cards = tutorialManager.GetConfiguredCards();
            Assert.AreEqual(1, cards.Count);
            Assert.AreEqual(tutCard1, cards[0]);
        }

        [Test]
        public void CompleteTutorial_HidesSpeechBubble_AndRestoresDecisionOverlay()
        {
            bool finishedInvoked = false;
            tutorialManager.OnTutorialFinished += () => finishedInvoked = true;

            tutorialManager.PresentTutorialStep(tutCard1);
            Assert.IsTrue(tutorialManager.IsTutorialActive);

            tutorialManager.CompleteTutorial();

            Assert.IsFalse(tutorialManager.IsTutorialActive);
            Assert.IsFalse(speechBubble.IsVisible);
            Assert.IsTrue(decisionOverlay.IsVisible);
            Assert.IsTrue(finishedInvoked);
        }

        [Test]
        public void TypewriterConfig_DefaultsToActive_AndCanBeConfigured()
        {
            Assert.IsTrue(tutorialManager.UseTypewriter);
            Assert.Greater(tutorialManager.TypewriterCharactersPerSecond, 0f);

            tutorialManager.UseTypewriter = false;
            tutorialManager.TypewriterCharactersPerSecond = 60f;

            Assert.IsFalse(tutorialManager.UseTypewriter);
            Assert.AreEqual(60f, tutorialManager.TypewriterCharactersPerSecond);
        }

        [Test]
        public void IsCampaignTutorialCard_IdentifiesCampaignCard_AndKeepsInitialTutorialFalse()
        {
            var campaignCard = ElectionCampaignDefinition.CreateDefaultTutorialCard();

            Assert.IsTrue(tutorialManager.IsCampaignTutorialCard(campaignCard));
            Assert.IsFalse(tutorialManager.IsTutorialCard(campaignCard));
            Assert.IsFalse(tutorialManager.IsCampaignTutorialCard(tutCard1));
            Assert.IsFalse(tutorialManager.IsCampaignTutorialCard(mainCard));
        }

        [Test]
        public void PresentCampaignTutorial_AdvancesConfiguredStepsInOrder_SuppressesPaperAndDecisionUI_AndUnlocksConversionOnFinish()
        {
            var campaignCard = ElectionCampaignDefinition.CreateDefaultTutorialCard();
            catalog.RegisterCard(campaignCard, isTutorial: true);

            stateMachine.RunState.calendar.currentMonthIndex = 37;
            Assert.IsTrue(ElectionRules.TryStartCampaign(stateMachine.RunState));
            Assert.IsFalse(stateMachine.RunState.election.isConversionUnlocked);

            stateMachine.DeckState.priorityDrawPile.Clear();
            stateMachine.DeckState.InjectCard(campaignCard.id, onTop: true, forceRestore: true);
            Assert.IsTrue(stateMachine.DrawAndPresentProposal(catalog.Cards));
            Assert.AreEqual(campaignCard.id, stateMachine.CurrentCard.id);

            tutorialManager.TutorialNpcName = "Secretário";
            tutorialManager.CampaignStepConfigurations.Add(new TutorialStepConfig { dialogueText = "Passo 1 da campanha." });
            tutorialManager.CampaignStepConfigurations.Add(new TutorialStepConfig { dialogueText = "Passo 2 da campanha." });

            bool started = false;
            bool finished = false;
            var startedSteps = new List<int>();
            tutorialManager.OnCampaignTutorialStarted += () => started = true;
            tutorialManager.OnCampaignTutorialStepStarted += idx => startedSteps.Add(idx);
            tutorialManager.OnCampaignTutorialFinished += () => finished = true;

            tutorialManager.PresentCampaignTutorial(campaignCard);

            Assert.IsTrue(started);
            Assert.IsTrue(tutorialManager.IsTutorialActive);
            Assert.IsTrue(tutorialManager.IsCampaignTutorialActive);
            Assert.IsTrue(speechBubble.IsVisible);
            Assert.AreEqual("Secretário", speechBubble.CurrentSpeaker);
            Assert.AreEqual("Passo 1 da campanha.", speechBubble.CurrentText);
            Assert.IsFalse(decisionOverlay.IsVisible);

            // Avança do passo 0 para o passo 1
            speechBubble.HandleAdvanceAction();

            Assert.IsTrue(tutorialManager.IsCampaignTutorialActive);
            Assert.AreEqual(1, tutorialManager.CurrentStepIndex);
            Assert.AreEqual("Passo 2 da campanha.", speechBubble.CurrentText);
            Assert.IsFalse(finished);

            // Conclui o último passo -> encerra tutorial e libera conversão de campanha
            speechBubble.HandleAdvanceAction();

            Assert.IsTrue(finished);
            Assert.IsFalse(tutorialManager.IsTutorialActive);
            Assert.IsFalse(tutorialManager.IsCampaignTutorialActive);
            Assert.IsFalse(speechBubble.IsVisible);
            Assert.IsTrue(decisionOverlay.IsVisible);
            Assert.AreEqual(new[] { 0, 1 }, startedSteps.ToArray());
            Assert.IsTrue(stateMachine.RunState.election.isConversionUnlocked);
        }

        [Test]
        public void PresentCampaignTutorial_WhenNoStepsConfigured_UsesDefaultFallbackSteps_AndCompletes()
        {
            var campaignCard = ElectionCampaignDefinition.CreateDefaultTutorialCard();
            bool finished = false;
            tutorialManager.OnCampaignTutorialFinished += () => finished = true;

            tutorialManager.CampaignStepConfigurations.Clear();
            tutorialManager.PresentCampaignTutorial(campaignCard);

            Assert.IsTrue(tutorialManager.IsCampaignTutorialActive);
            Assert.IsFalse(string.IsNullOrWhiteSpace(speechBubble.CurrentText));

            int safety = 0;
            while (tutorialManager.IsCampaignTutorialActive && safety < 10)
            {
                speechBubble.HandleAdvanceAction();
                safety++;
            }

            Assert.AreEqual(4, safety);
            Assert.IsTrue(finished);
            Assert.IsFalse(tutorialManager.IsTutorialActive);
        }

        [Test]
        public void PresentCampaignTutorial_UsesCampaignNpcNameOverride_WhenProvided()
        {
            var campaignCard = ElectionCampaignDefinition.CreateDefaultTutorialCard();
            tutorialManager.TutorialNpcName = "Secretário";
            tutorialManager.CampaignNpcName = "Chefe de Campanha";
            tutorialManager.CampaignStepConfigurations.Add(new TutorialStepConfig { dialogueText = "Briefing especial." });

            tutorialManager.PresentCampaignTutorial(campaignCard);

            Assert.AreEqual("Chefe de Campanha", speechBubble.CurrentSpeaker);
            Assert.AreEqual("Briefing especial.", speechBubble.CurrentText);
        }
    }
}
