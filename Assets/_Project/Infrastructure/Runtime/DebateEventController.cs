using System;
using Mandato.Content;
using Mandato.Core;
using Mandato.Presentation;
using Mandato.Run;
using Mandato.UI;
using UnityEngine;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Contrato entre o <see cref="DebateEventLauncher"/> (no gabinete) e o controller da cena do Estúdio de TV.
    /// </summary>
    public interface IDebateEventController
    {
        void Initialize(RunState runState, Action<InteractiveEventResult> onCompleted);
    }

    /// <summary>
    /// Controlador de fluxo do minigame de Debate Presidencial (Mês 6 / Junho 2029).
    /// Vive na cena aditiva <c>Event_ElectionDebate</c> e conecta <see cref="DebateSession"/> (Run),
    /// <see cref="DebateHudPresenter"/> (UI) e <see cref="DebateStudioPresentation"/> (Presentation).
    /// </summary>
    public class DebateEventController : MonoBehaviour, IDebateEventController
    {
        [Header("Referências da Cena do Estúdio")]
        [SerializeField] private DebateHudPresenter hudPresenter;
        [SerializeField] private DebateStudioPresentation studioPresentation;
        [SerializeField] private DebatePodiumScreenPresenter playerPodiumScreen;
        [SerializeField] private DebatePodiumScreenPresenter rivalPodiumScreen;

        [Header("Fallback de Personagem")]
        [SerializeField] private CharacterDefinition fallbackPlayerCharacter;

        private DebateSession session;
        private ElectionBalance balance;
        private Action<InteractiveEventResult> onCompletedCallback;
        private bool isWaitingFeedback = false;
        private bool isCompleted = false;
        private string cachedPlayerDisplayName;
        private string cachedRivalDisplayName;
        private bool lastDuelFinishedMd3 = false;
        private bool lastMd3PlayerWon = false;

        public DebateSession ActiveSession => session;

        private void Start()
        {
            // Permite testar Event_ElectionDebate.unity diretamente no Editor sem passar pelo gabinete
            if (session == null)
            {
                Initialize(new RunState(seed: 2029), _ => Debug.Log("[DebateEventController] Sessão standalone concluída."));
            }
        }

        public void Initialize(RunState runState, Action<InteractiveEventResult> onCompleted)
        {
            onCompletedCallback = onCompleted;
            isCompleted = false;
            isWaitingFeedback = false;

            balance = ElectionRules.BalanceOf(runState);
            session = DebateSession.CreateFromRun(runState);

            if (hudPresenter == null)
                hudPresenter = GetComponentInChildren<DebateHudPresenter>(includeInactive: true)
                            ?? FindFirstObjectByType<DebateHudPresenter>(FindObjectsInactive.Include);

            if (studioPresentation == null)
                studioPresentation = GetComponentInChildren<DebateStudioPresentation>(includeInactive: true)
                                  ?? FindFirstObjectByType<DebateStudioPresentation>(FindObjectsInactive.Include);

            ResolvePodiumScreens();

            var playerCharacter = ResolvePlayerCharacter(runState, out string resolvedCharId);

            if (studioPresentation != null)
            {
                studioPresentation.SetupRival(ResolveRivalPrefab(session.Rival));
                studioPresentation.SetupPlayer(playerCharacter != null ? playerCharacter.modelPrefab : null);
            }

            string playerDisplayName = playerCharacter != null && !string.IsNullOrEmpty(playerCharacter.displayName)
                ? playerCharacter.displayName
                : (!string.IsNullOrWhiteSpace(resolvedCharId) ? resolvedCharId : "Senhor Centrão");
            string rivalDisplayName = session.Rival != null ? session.Rival.GetDisplayName() : "OPONENTE";
            cachedPlayerDisplayName = playerDisplayName;
            cachedRivalDisplayName = rivalDisplayName;
            lastDuelFinishedMd3 = false;
            lastMd3PlayerWon = false;
            playerPodiumScreen?.SetCandidate(playerDisplayName);
            rivalPodiumScreen?.SetCandidate(rivalDisplayName);
            UpdatePodiumScores();

            if (hudPresenter != null)
            {
                hudPresenter.EnsureInitialized();
                hudPresenter.OnActionSelected -= HandlePlayerActionSelected;
                hudPresenter.OnActionSelected += HandlePlayerActionSelected;
                hudPresenter.OnExitRequested -= HandleExitRequested;
                hudPresenter.OnExitRequested += HandleExitRequested;

                hudPresenter.SetHeader(rivalDisplayName, session.RivalRelation);
                hudPresenter.RenderState(session, session.GetRevealedProbabilities());
                StartRoundBanner(isFirstRound: true);
            }
            else
            {
                Debug.LogError("[DebateEventController] DebateHudPresenter não encontrado na cena do debate!", this);
            }
        }

        private void ResolvePodiumScreens()
        {
            if (playerPodiumScreen != null && rivalPodiumScreen != null) return;

            var screens = FindObjectsByType<DebatePodiumScreenPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var screen in screens)
            {
                if (screen == null) continue;
                if (screen.IsPlayerSide && playerPodiumScreen == null)
                    playerPodiumScreen = screen;
                else if (!screen.IsPlayerSide && rivalPodiumScreen == null)
                    rivalPodiumScreen = screen;
            }
        }

        private void UpdatePodiumScores()
        {
            if (session == null) return;
            UpdatePodiumScores(session.PlayerScoreInCurrentMd3, session.RivalScoreInCurrentMd3);
        }

        private void UpdatePodiumScores(int playerScore, int rivalScore)
        {
            playerPodiumScreen?.SetScore(playerScore);
            rivalPodiumScreen?.SetScore(rivalScore);
        }

        private CharacterDefinition ResolvePlayerCharacter(RunState runState, out string requestedCharId)
        {
            requestedCharId = !string.IsNullOrEmpty(runState?.activeCharacterId)
                ? runState.activeCharacterId
                : CharacterSelectionPersistence.Load();

            if (!string.IsNullOrWhiteSpace(requestedCharId))
            {
                var found = FindCharacterByQuery(requestedCharId);
                if (found != null)
                    return found;
            }

            if (fallbackPlayerCharacter != null)
                return fallbackPlayerCharacter;

            return FindCharacterByQuery("SenhorCentrao")
                ?? FindCharacterByQuery("1")
                ?? FindCharacterByQuery("Senhor Centrão");
        }

        private static CharacterDefinition FindCharacterByQuery(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;

            var catalogChars = MandatoBootstrap.Instance?.Catalog?.Characters;
            if (catalogChars != null)
            {
                if (catalogChars.TryGetValue(query, out var directDef) && directDef != null)
                    return directDef;

                foreach (var kvp in catalogChars)
                {
                    if (MatchesCharacter(kvp.Value, query))
                        return kvp.Value;
                }
            }

            var resourceChars = Resources.LoadAll<CharacterDefinition>("");
            if (resourceChars != null)
            {
                foreach (var c in resourceChars)
                {
                    if (MatchesCharacter(c, query))
                        return c;
                }
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CharacterDefinition");
            foreach (var g in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                var c = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterDefinition>(path);
                if (MatchesCharacter(c, query))
                    return c;
            }
#endif

            return null;
        }

        private static bool MatchesCharacter(CharacterDefinition def, string charId)
        {
            if (def == null || string.IsNullOrEmpty(charId)) return false;
            return (!string.IsNullOrEmpty(def.id) && string.Equals(def.id, charId, StringComparison.OrdinalIgnoreCase))
                || string.Equals(def.name, charId, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(def.displayName) && string.Equals(def.displayName, charId, StringComparison.OrdinalIgnoreCase));
        }

        private static GameObject ResolveRivalPrefab(DebateRivalConfig rival)
        {
            if (rival?.npc?.prefab != null)
                return rival.npc.prefab;

            var npcCatalog = MandatoBootstrap.Instance?.NpcCatalog;
            if (npcCatalog != null)
            {
                string id = rival != null ? rival.GetNpcId() : string.Empty;
                if (!string.IsNullOrEmpty(id) && npcCatalog.TryGetValue(id, out var exactNpc) && exactNpc?.prefab != null)
                    return exactNpc.prefab;

                foreach (var kvp in npcCatalog)
                {
                    if (kvp.Value?.prefab != null)
                        return kvp.Value.prefab;
                }
            }

            return null;
        }

        private void OnDestroy()
        {
            studioPresentation?.SetSplitScreenZoomActive(false);
            if (hudPresenter != null)
            {
                hudPresenter.OnActionSelected -= HandlePlayerActionSelected;
                hudPresenter.OnExitRequested -= HandleExitRequested;
            }
        }

        private void HandlePlayerActionSelected(DebateAction action)
        {
            if (session == null || session.IsFinished || isWaitingFeedback || isCompleted) return;

            isWaitingFeedback = true;
            hudPresenter?.SetActionsInteractable(false);

            var report = session.SubmitPlayerAction(action);
            if (report == null)
            {
                isWaitingFeedback = false;
                hudPresenter?.SetActionsInteractable(true);
                return;
            }

            string rivalLine = session.Rival != null ? session.Rival.GetLineForAction(report.rivalAction) : string.Empty;
            lastDuelFinishedMd3 = report.md3JustFinished;
            lastMd3PlayerWon = report.md3PlayerWon;
            hudPresenter?.ShowDuelFeedback(report, rivalLine);

            if (hudPresenter != null)
            {
                hudPresenter.PlayDuelClash(
                    report,
                    onImpact: () =>
                    {
                        studioPresentation?.TriggerClashImpact(report);
                        hudPresenter.RenderState(session, session.GetRevealedProbabilities());
                        UpdatePodiumScores(report.playerScoreInMd3, report.rivalScoreInMd3);
                    },
                    onFinished: () =>
                    {
                        studioPresentation?.ResetStudioLighting();
                        OnDuelPresentationFinished();
                    });
            }
            else if (studioPresentation != null)
            {
                studioPresentation.PlayDuelFeedback(report, OnDuelPresentationFinished);
            }
            else
            {
                RenderPostDuelFallback();
            }
        }

        private void RenderPostDuelFallback()
        {
            UpdatePodiumScores();
            OnDuelPresentationFinished();
        }

        private void OnDuelPresentationFinished()
        {
            isWaitingFeedback = false;

            if (session == null) return;

            if (session.IsFinished)
            {
                if (hudPresenter != null)
                {
                    hudPresenter.ShowSummary(session.Md3WinsCount, session.TotalMd3Count, session.Rival.GetDisplayName());
                }
                else
                {
                    CompleteAndReturn();
                }
            }
            else if (lastDuelFinishedMd3)
            {
                lastDuelFinishedMd3 = false;
                hudPresenter?.RenderState(session, session.GetRevealedProbabilities());
                StartRoundBanner(isFirstRound: false);
            }
            else
            {
                hudPresenter?.RenderState(session, session.GetRevealedProbabilities());
                UpdatePodiumScores();
                hudPresenter?.SetActionsInteractable(true);
            }
        }

        private void StartRoundBanner(bool isFirstRound)
        {
            if (session == null || hudPresenter == null)
            {
                isWaitingFeedback = false;
                hudPresenter?.SetActionsInteractable(true);
                return;
            }

            isWaitingFeedback = true;
            hudPresenter.SetActionsInteractable(false);
            hudPresenter.PlayRoundBanner(
                roundNumber: session.CurrentMd3Index + 1,
                totalRounds: session.TotalMd3Count,
                playerName: cachedPlayerDisplayName,
                playerMd5Score: session.Md3WinsCount,
                rivalName: cachedRivalDisplayName,
                rivalMd5Score: session.Md3LossesCount,
                isFirstRound: isFirstRound,
                onFinished: () =>
                {
                    isWaitingFeedback = false;
                    if (session != null && !session.IsFinished)
                    {
                        hudPresenter?.SetActionsInteractable(true);
                    }
                },
                onBannerEnter: () =>
                {
                    studioPresentation?.SetSplitScreenZoomActive(true);
                    UpdatePodiumScores();
                    if (!isFirstRound)
                    {
                        studioPresentation?.PlayRoundEndReactions(lastMd3PlayerWon);
                    }
                },
                onBannerExit: () =>
                {
                    studioPresentation?.SetSplitScreenZoomActive(false);
                    studioPresentation?.ReturnCandidatesToIdle();
                });
        }

        private void HandleExitRequested()
        {
            CompleteAndReturn();
        }

        private void CompleteAndReturn()
        {
            if (isCompleted) return;
            isCompleted = true;

            var md3Results = session != null ? session.GetMd3ResultsCopy() : new bool[5];
            int wins = session != null ? session.Md3WinsCount : 0;
            int total = session != null ? session.TotalMd3Count : 5;
            string rivalName = session?.Rival?.GetDisplayName() ?? "Oposição";

            var result = new InteractiveEventResult
            {
                eventId = balance != null ? balance.debateEventId : "ElectionDebate",
                eventTitle = "Debate Presidencial 2029",
                wasCompleted = true,
                debateMd3Results = md3Results,
                historyNpcName = rivalName,
                historyDetails = $"Debate na TV contra {rivalName}: {wins}/{total} rodadas MD3 vencidas."
            };

            onCompletedCallback?.Invoke(result);
        }
    }
}
