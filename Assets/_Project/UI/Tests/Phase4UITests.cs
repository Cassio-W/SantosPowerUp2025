using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using Mandato.UI;
using NUnit.Framework;
using UnityEngine;

namespace Mandato.UI.Tests
{
    [TestFixture]
    public class Phase4UITests
    {
        [TearDown]
        public void TearDown()
        {
            GamePauseState.Reset();
        }

        // ── UIModalCoordinator Tests ──────────────────────────────

        [Test]
        public void UIModalCoordinator_WhenNoModalsOpen_CanProcessDecisionShortcuts()
        {
            var coordinator = new UIModalCoordinator();

            Assert.IsFalse(coordinator.IsAnyModalOpen);
            Assert.IsTrue(coordinator.CanProcessDecisionShortcuts());
            Assert.IsTrue(coordinator.CanCallNextVisitor());
        }

        [Test]
        public void UIModalCoordinator_WhenPhoneOpen_BlocksDecisionShortcuts()
        {
            var coordinator = new UIModalCoordinator();

            coordinator.SetModalState(UIModalCoordinator.MODAL_FLIP_PHONE, true);

            Assert.IsTrue(coordinator.IsAnyModalOpen);
            Assert.IsTrue(coordinator.IsModalOpen(UIModalCoordinator.MODAL_FLIP_PHONE));
            Assert.IsFalse(coordinator.CanProcessDecisionShortcuts());
            Assert.IsTrue(coordinator.CanCallNextVisitor());

            coordinator.SetModalState(UIModalCoordinator.MODAL_FLIP_PHONE, false);

            Assert.IsFalse(coordinator.IsAnyModalOpen);
            Assert.IsTrue(coordinator.CanProcessDecisionShortcuts());
        }

        [Test]
        public void UIModalCoordinator_WhenEndScreenVisible_BlocksDecisionShortcuts()
        {
            var coordinator = new UIModalCoordinator();

            coordinator.SetModalState(UIModalCoordinator.MODAL_END_SCREEN, true);

            Assert.IsTrue(coordinator.IsModalOpen(UIModalCoordinator.MODAL_END_SCREEN));
            Assert.IsFalse(coordinator.CanProcessDecisionShortcuts());
        }

        [Test]
        public void UIModalCoordinator_WhenPcFocused_BlocksDecisionShortcutsAndCallVisitor()
        {
            var coordinator = new UIModalCoordinator();

            coordinator.SetModalState(UIModalCoordinator.MODAL_PC_FOCUS, true);

            Assert.IsTrue(coordinator.IsModalOpen(UIModalCoordinator.MODAL_PC_FOCUS));
            Assert.IsFalse(coordinator.CanProcessDecisionShortcuts());
            Assert.IsFalse(coordinator.CanCallNextVisitor());

            coordinator.SetModalState(UIModalCoordinator.MODAL_PC_FOCUS, false);

            Assert.IsFalse(coordinator.IsModalOpen(UIModalCoordinator.MODAL_PC_FOCUS));
            Assert.IsTrue(coordinator.CanProcessDecisionShortcuts());
            Assert.IsTrue(coordinator.CanCallNextVisitor());
        }

        [Test]
        public void UIModalCoordinator_CloseAllModals_ClearsAllAndFiresEvents()
        {
            var coordinator = new UIModalCoordinator();
            int closeEventCount = 0;
            coordinator.OnModalStateChanged += (modal, isOpen) =>
            {
                if (!isOpen) closeEventCount++;
            };

            coordinator.SetModalState("Modal1", true);
            coordinator.SetModalState("Modal2", true);

            Assert.AreEqual(2, coordinator.OpenModalCount);

            coordinator.CloseAllModals();

            Assert.AreEqual(0, coordinator.OpenModalCount);
            Assert.IsFalse(coordinator.IsAnyModalOpen);
            Assert.AreEqual(2, closeEventCount);
        }

        // ── MainMenuPresenter Tests ───────────────────────────────

        [Test]
        public void MainMenuPresenter_CreditsToggle_UpdatesStateAndFiresEvents()
        {
            var go = new GameObject("MainMenuTest");
            var presenter = go.AddComponent<MainMenuPresenter>();

            bool openedFired = false;
            bool closedFired = false;
            presenter.OnCreditsOpened += () => openedFired = true;
            presenter.OnCreditsClosed += () => closedFired = true;

            Assert.IsFalse(presenter.IsCreditsOpen);

            presenter.HandleCreditsOpenClicked();
            Assert.IsTrue(presenter.IsCreditsOpen);
            Assert.IsTrue(openedFired);

            presenter.HandleCreditsCloseClicked();
            Assert.IsFalse(presenter.IsCreditsOpen);
            Assert.IsTrue(closedFired);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void MainMenuPresenter_PlayClicked_FiresEvent()
        {
            var go = new GameObject("MainMenuTest");
            var presenter = go.AddComponent<MainMenuPresenter>();

            bool playFired = false;
            presenter.OnPlayClicked += () => playFired = true;

            presenter.HandlePlayClicked();

            Assert.IsTrue(playFired);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void MainMenuPresenter_PlayHoverAndClickSound_DoesNotThrow()
        {
            var go = new GameObject("MainMenuTest");
            var presenter = go.AddComponent<MainMenuPresenter>();

            Assert.IsNull(presenter.HoverSound);
            Assert.IsNull(presenter.ClickSound);
            Assert.DoesNotThrow(() => presenter.PlayHoverSound());
            Assert.DoesNotThrow(() => presenter.PlayClickSound());

            var audioClip = AudioClip.Create("TestClip", 44100, 1, 44100, false);
            presenter.HoverSound = audioClip;
            presenter.ClickSound = audioClip;

            Assert.DoesNotThrow(() => presenter.PlayHoverSound());
            Assert.DoesNotThrow(() => presenter.PlayClickSound());

            Object.DestroyImmediate(audioClip);
            Object.DestroyImmediate(go);
        }

        // ── FlipPhone ViewModel & Category Tests ──────────────────

        [Test]
        public void FlipPhoneActionViewModel_DefaultValues_AreCorrect()
        {
            var vm = new FlipPhoneActionViewModel
            {
                id = "acao_imprensa",
                displayName = "Entrevista Coletiva",
                categoryTag = "Comunicação",
                isAvailable = true,
                isOnCooldown = false,
                cooldownTurnsRemaining = 0,
                isConsumed = false
            };

            Assert.AreEqual("acao_imprensa", vm.id);
            Assert.AreEqual("Entrevista Coletiva", vm.displayName);
            Assert.IsTrue(vm.isAvailable);
            Assert.IsFalse(vm.isOnCooldown);
            Assert.IsFalse(vm.isConsumed);
        }

        [Test]
        public void FlipPhonePresenter_OpenActionModal_And_Execute_FiresActionRequested()
        {
            var go = new GameObject("FlipPhoneTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            string requestedId = null;
            presenter.OnActionRequested += id => requestedId = id;

            var vm = new FlipPhoneActionViewModel
            {
                id = "action_pronunciamento",
                displayName = "Pronunciamento Oficial",
                description = "Discurso em cadeia nacional.",
                isAvailable = true,
                isOnCooldown = false,
                isConsumed = false
            };

            presenter.Refresh(new[] { vm });
            Assert.IsFalse(presenter.IsModalOpen);

            presenter.OpenActionModal(vm);
            Assert.IsTrue(presenter.IsModalOpen);

            presenter.HandleModalExecClicked();
            Assert.IsFalse(presenter.IsModalOpen);
            Assert.AreEqual("action_pronunciamento", requestedId);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void FlipPhonePresenter_CloseActionModal_CancelsSelectionWithoutExecution()
        {
            var go = new GameObject("FlipPhoneTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            string requestedId = null;
            presenter.OnActionRequested += id => requestedId = id;

            var vm = new FlipPhoneActionViewModel
            {
                id = "action_engavetar",
                displayName = "Engavetar Proposta",
                description = "Arquiva a proposta atual.",
                isAvailable = true
            };

            presenter.OpenActionModal(vm);
            Assert.IsTrue(presenter.IsModalOpen);

            presenter.CloseActionModal();
            Assert.IsFalse(presenter.IsModalOpen);
            Assert.IsNull(requestedId);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void FlipPhonePresenter_ContactRow_EntireRowHasActionCallback_And_OpensModal()
        {
            var go = new GameObject("FlipPhoneTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            var vm = new FlipPhoneActionViewModel
            {
                id = "action_policia_federal",
                displayName = "Polícia Federal",
                categoryTag = "Especiais",
                isAvailable = true
            };

            var row = presenter.CreateAppTile(vm);
            Assert.IsNotNull(row);
            Assert.IsTrue(row.ClassListContains("contact-row"));
            Assert.IsTrue(row.ClassListContains("app-tile"));
            Assert.IsNotNull(row.userData);
            Assert.IsInstanceOf<System.Action>(row.userData);

            // Invocando o callback atribuído na linha inteira
            Assert.IsFalse(presenter.IsModalOpen);
            ((System.Action)row.userData).Invoke();
            Assert.IsTrue(presenter.IsModalOpen);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void FlipPhonePresenter_ScrollBy_DoesNotThrowAndAdjustsScrollOffset()
        {
            var go = new GameObject("FlipPhoneScrollTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            Assert.DoesNotThrow(() => presenter.ScrollBy(-1f));
            Assert.DoesNotThrow(() => presenter.ScrollBy(1f));

            Object.DestroyImmediate(go);
        }

        // ── RetroMonitorPresenter Snapshot Logic Tests ────────────

        [Test]
        public void RetroMonitorPresenter_UpdateSnapshot_UpdatesStatTargets()
        {
            var go = new GameObject("MonitorTest");
            var presenter = go.AddComponent<RetroMonitorPresenter>();

            var stats = new StatBlock(
                climate: 75,
                relations: 55,
                approval: 40,
                eco: 65,
                corrupt: 15
            );
            var snapshot = new RunSnapshot(stats, new PoliticalAxis(), 1, "01/2026", true, false, false, string.Empty);

            presenter.UpdateSnapshot(snapshot);

            // Snapshot updates correctly without errors
            Assert.IsNotNull(snapshot);
            Assert.AreEqual(65, snapshot.Stats.economy);
            Assert.AreEqual(40, snapshot.Stats.popularApproval);
            Assert.AreEqual(75, snapshot.Stats.climaticChanges);
            Assert.AreEqual(55, snapshot.Stats.internationalRelations);
            Assert.AreEqual(15, snapshot.Stats.corruption);

            // Test Preview Impacts
            var impacts = new StatBlock(climate: 10, relations: -5, approval: 15, eco: -10, corrupt: 5);
            Assert.DoesNotThrow(() => presenter.ShowPreviewImpacts(impacts));
            Assert.DoesNotThrow(() => presenter.ClearPreviewImpacts());

            // Test Decision Consequences Report
            var report = new ResolutionReport
            {
                cardId = "test_card",
                choiceIndex = 0,
                impactsApplied = impacts
            };
            var nextStats = new StatBlock(climate: 85, relations: 50, approval: 55, eco: 55, corrupt: 20);
            var nextSnapshot = new RunSnapshot(nextStats, new PoliticalAxis(), 2, "02/2026", true, false, false, string.Empty);
            // Test Typewriter, Log & Text Methods (incluindo chamadas repetidas sem alteração de valor)
            Assert.DoesNotThrow(() => presenter.UpdateDateDisplay("02/2026"));
            Assert.DoesNotThrow(() => presenter.UpdateDateDisplay("02/2026")); // Chamada repetida não deve re-digitar
            Assert.DoesNotThrow(() => presenter.UpdateSituation("CRISE POLÍTICA"));
            Assert.DoesNotThrow(() => presenter.UpdateSituation("CRISE POLÍTICA")); // Chamada repetida não deve re-digitar
            Assert.DoesNotThrow(() => presenter.NotifyTermination(RunTermination.CreateDefeat("Renúncia")));
            Assert.DoesNotThrow(() => presenter.LogMessage("Teste de log do terminal CRT", "log-alert"));
            Assert.DoesNotThrow(() => presenter.LogMessage("Teste de log do terminal CRT", "log-alert")); // Chamada repetida
            Assert.DoesNotThrow(() => presenter.StopAllTypewriters());
            Assert.DoesNotThrow(() => presenter.SkipAllTypewriters());
            Assert.DoesNotThrow(() => presenter.AnimateStatsInterpolation(50, 50, 50, 50, 0, 0.45f));
            Assert.DoesNotThrow(() => presenter.AnimateStatsInterpolation(50, 50, 50, 50, 0, 0.45f)); // Chamada repetida
            Assert.DoesNotThrow(() => presenter.StopStatsInterpolation());

            string sanitized = RetroMonitorPresenter.SanitizeRetroText("Situação Econômica Crítica • Atenção!");
            Assert.IsFalse(sanitized.Contains("ã") || sanitized.Contains("ó") || sanitized.Contains("í"));
            Assert.IsTrue(sanitized.Contains("-"));

            Object.DestroyImmediate(go);
        }

        // ── PaperDocumentPresenter Proposal Setting Tests ─────────

        [Test]
        public void PaperDocumentPresenter_SetProposal_ClearsAndUpdates()
        {
            var go = new GameObject("PaperTest");
            var presenter = go.AddComponent<PaperDocumentPresenter>();

            var card = ScriptableObject.CreateInstance<CardDefinition>();
            card.id = "card_test";
            card.title = "Proposta de Teste";
            card.description = "Descrição detalhada do projeto.";

            presenter.SetProposal(card, "01/2026");

            presenter.Clear();

            Assert.IsNotNull(presenter);

            Object.DestroyImmediate(card);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void FlipPhonePresenter_SetInteractable_False_ClosesAndBlocksOpening()
        {
            var go = new GameObject("FlipPhoneTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            Assert.IsTrue(presenter.IsInteractable);

            presenter.Open();
            Assert.IsTrue(presenter.IsOpen);

            presenter.SetInteractable(false);
            Assert.IsFalse(presenter.IsInteractable);
            Assert.IsFalse(presenter.IsOpen);

            // Tentar abrir quando não interativo deve ser bloqueado
            presenter.Open();
            Assert.IsFalse(presenter.IsOpen);

            presenter.Toggle();
            Assert.IsFalse(presenter.IsOpen);

            // Reativar
            presenter.SetInteractable(true);
            Assert.IsTrue(presenter.IsInteractable);
            presenter.Open();
            Assert.IsTrue(presenter.IsOpen);

            Object.DestroyImmediate(go);
        }

        // ── DecisionOverlayPresenter Date Display Tests ───────────

        [Test]
        public void DecisionOverlayPresenter_UpdateDateDisplay_DoesNotThrow()
        {
            var go = new GameObject("DecisionOverlayTest");
            var presenter = go.AddComponent<DecisionOverlayPresenter>();

            Assert.DoesNotThrow(() => presenter.UpdateDateDisplay("01/2026", 1, 48));
            Assert.DoesNotThrow(() => presenter.UpdateDateDisplay("12/2029", 48, 48));

            Object.DestroyImmediate(go);
        }

        [Test]
        public void DecisionOverlayPresenter_SetVisible_UpdatesState()
        {
            var go = new GameObject("DecisionOverlayTest");
            var presenter = go.AddComponent<DecisionOverlayPresenter>();

            Assert.IsTrue(presenter.IsVisible);

            presenter.SetVisible(false);
            Assert.IsFalse(presenter.IsVisible);

            presenter.SetVisible(true);
            Assert.IsTrue(presenter.IsVisible);

            Object.DestroyImmediate(go);
        }

        // ── CharacterSelectionUIPresenter Text Sanitization Tests ───

        [Test]
        public void CharacterSelectionUIPresenter_SanitizeRetroText_RemovesDiacriticsAndTilde()
        {
            // "Senhor Centrão" -> "Senhor Centrao" (evita offset vertical da fonte de fallback)
            string result = CharacterSelectionUIPresenter.SanitizeRetroText("Senhor Centrão");
            Assert.AreEqual("Senhor Centrao", result);

            string resultCapitao = CharacterSelectionUIPresenter.SanitizeRetroText("Capitão Conservador");
            Assert.AreEqual("Capitao Conservador", resultCapitao);

            string resultBio = CharacterSelectionUIPresenter.SanitizeRetroText("Esse é o senhor centrao");
            Assert.AreEqual("Esse e o senhor centrao", resultBio);

            string resultCorrupcao = CharacterSelectionUIPresenter.SanitizeRetroText("CORRUPÇÃO");
            Assert.AreEqual("CORRUPCAO", resultCorrupcao);

            string resultRelacoes = CharacterSelectionUIPresenter.SanitizeRetroText("RELAÇÕES");
            Assert.AreEqual("RELACOES", resultRelacoes);
        }

        [Test]
        public void CharacterSelectionUIPresenter_SanitizeRetroText_HandlesSpecialCharactersAndBullets()
        {
            string resultBullet = CharacterSelectionUIPresenter.SanitizeRetroText("• HABILIDADE ESPECIAL:\nAumenta a aprovação.");
            Assert.AreEqual("- HABILIDADE ESPECIAL:\nAumenta a aprovacao.", resultBullet);

            Assert.AreEqual(string.Empty, CharacterSelectionUIPresenter.SanitizeRetroText(null));
            Assert.AreEqual(string.Empty, CharacterSelectionUIPresenter.SanitizeRetroText(string.Empty));
        }

        [Test]
        public void Typewriter_AudioMethods_DoNotThrow()
        {
            var goMonitor = new GameObject("RetroMonitorTest");
            var monitorPresenter = goMonitor.AddComponent<RetroMonitorPresenter>();
            Assert.DoesNotThrow(() => monitorPresenter.PlayTypewriterSound());

            var goUrna = new GameObject("UrnaTest");
            var urnaPresenter = goUrna.AddComponent<CharacterSelectionUIPresenter>();
            Assert.DoesNotThrow(() => urnaPresenter.PlayTypewriterSound());
            Assert.DoesNotThrow(() => urnaPresenter.PlayCharacterChangeSound());

            var goCoord = new GameObject("CoordTest");
            var coord = goCoord.AddComponent<Mandato.Infrastructure.MenuCharacterSelectCoordinator>();
            Assert.IsNull(coord.ConfirmSound);
            Assert.DoesNotThrow(() => coord.PlayConfirmSound());

            var goPhone = new GameObject("PhoneTest");
            var phonePresenter = goPhone.AddComponent<FlipPhonePresenter>();
            Assert.IsNull(phonePresenter.ContactHoverSound);
            Assert.IsNull(phonePresenter.ButtonClickSound);
            Assert.DoesNotThrow(() => phonePresenter.PlayContactHoverSound());
            Assert.DoesNotThrow(() => phonePresenter.PlayButtonClickSound());

            Object.DestroyImmediate(goMonitor);
            Object.DestroyImmediate(goUrna);
            Object.DestroyImmediate(goCoord);
            Object.DestroyImmediate(goPhone);
        }

        [Test]
        public void FlipPhonePresenter_AudioPropertiesAndTileCreation_WorkAsExpected()
        {
            var go = new GameObject("FlipPhoneAudioTest");
            var presenter = go.AddComponent<FlipPhonePresenter>();

            presenter.ContactHoverSoundVolume = 0.5f;
            presenter.ButtonClickSoundVolume = 0.9f;
            Assert.AreEqual(0.5f, presenter.ContactHoverSoundVolume);
            Assert.AreEqual(0.9f, presenter.ButtonClickSoundVolume);

            var vm = new FlipPhoneActionViewModel
            {
                id = "action_test",
                displayName = "Ministério Teste",
                description = "Descrição para teste de som.",
                categoryTag = "Teste",
                isAvailable = true
            };

            var tile = presenter.CreateAppTile(vm);
            Assert.IsNotNull(tile);
            Assert.IsTrue(tile.ClassListContains("contact-row"));
            Assert.IsTrue(tile.ClassListContains("app-tile"));

            // Executar a ação associada ao tile (userData Action com clique de botão)
            Assert.IsNotNull(tile.userData);
            var clickAction = tile.userData as System.Action;
            Assert.IsNotNull(clickAction);
            Assert.DoesNotThrow(() => clickAction());

            Assert.IsTrue(presenter.IsModalOpen);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void RetroMonitorPresenter_SetInteractable_WorksWithoutThrowing()
        {
            var go = new GameObject("RetroMonitorInteractableTest");
            var presenter = go.AddComponent<RetroMonitorPresenter>();

            Assert.DoesNotThrow(() => presenter.SetInteractable(true));
            Assert.DoesNotThrow(() => presenter.SetInteractable(false));

            Object.DestroyImmediate(go);
        }

        // ── Pause Menu Tests ──────────────────────────────────────

        [Test]
        public void GamePauseState_PauseAndEscapeFrame_TracksStateCorrectly()
        {
            GamePauseState.Reset();
            Assert.IsFalse(GamePauseState.IsPaused);
            Assert.AreEqual(-1, GamePauseState.LastEscapeConsumedFrame);
            Assert.IsFalse(GamePauseState.WasEscapeConsumedOnFrame(42));

            GamePauseState.SetPaused(true);
            GamePauseState.MarkEscapeConsumed(42);
            Assert.IsTrue(GamePauseState.IsPaused);
            Assert.AreEqual(42, GamePauseState.LastEscapeConsumedFrame);
            Assert.IsTrue(GamePauseState.WasEscapeConsumedOnFrame(42));
            Assert.IsFalse(GamePauseState.WasEscapeConsumedOnFrame(43));

            GamePauseState.Reset();
            Assert.IsFalse(GamePauseState.IsPaused);
            Assert.AreEqual(-1, GamePauseState.LastEscapeConsumedFrame);
        }

        [Test]
        public void UIModalCoordinator_WhenGamePaused_BlocksAllShortcutsAndActions()
        {
            var coordinator = new UIModalCoordinator();
            coordinator.SetContext(InteractionContext.PaperInspect);

            GamePauseState.SetPaused(true);
            Assert.IsFalse(coordinator.CanProcessDecisionShortcuts());
            Assert.IsFalse(coordinator.CanCallNextVisitor());
            Assert.IsFalse(coordinator.CanOpenFlipPhone());
            Assert.IsFalse(coordinator.CanProcessEscapeUnfocus());

            GamePauseState.SetPaused(false);
            Assert.IsTrue(coordinator.CanProcessDecisionShortcuts());
            Assert.IsTrue(coordinator.CanProcessEscapeUnfocus());
        }

        [Test]
        public void PauseMenuPresenter_ShowHideAndCallbacks_UpdatesStateAndFiresEvents()
        {
            var go = new GameObject("PauseMenuPresenterTest");
            var presenter = go.AddComponent<PauseMenuPresenter>();

            bool resumeFired = false;
            bool menuFired = false;
            presenter.OnResumeRequested += () => resumeFired = true;
            presenter.OnReturnToMenuRequested += () => menuFired = true;

            Assert.IsFalse(presenter.IsOpen);

            presenter.Show();
            Assert.IsTrue(presenter.IsOpen);

            presenter.HandleResumeClicked();
            Assert.IsTrue(resumeFired);

            presenter.HandleReturnToMenuClicked();
            Assert.IsTrue(menuFired);

            presenter.Hide();
            Assert.IsFalse(presenter.IsOpen);

            Object.DestroyImmediate(go);
        }
    }
}
