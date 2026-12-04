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

        private DebateSession session;
        private ElectionBalance balance;
        private Action<InteractiveEventResult> onCompletedCallback;
        private bool isWaitingFeedback = false;
        private bool isCompleted = false;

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

            if (studioPresentation != null)
            {
                studioPresentation.SetupRival(ResolveRivalPrefab(session.Rival));
            }

            if (hudPresenter != null)
            {
                hudPresenter.EnsureInitialized();
                hudPresenter.OnActionSelected -= HandlePlayerActionSelected;
                hudPresenter.OnActionSelected += HandlePlayerActionSelected;
                hudPresenter.OnExitRequested -= HandleExitRequested;
                hudPresenter.OnExitRequested += HandleExitRequested;

                hudPresenter.SetHeader(session.Rival.GetDisplayName(), session.RivalRelation);
                hudPresenter.RenderState(session, session.GetRevealedProbabilities());
                hudPresenter.SetActionsInteractable(true);
            }
            else
            {
                Debug.LogError("[DebateEventController] DebateHudPresenter não encontrado na cena do debate!", this);
            }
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
            hudPresenter?.ShowDuelFeedback(report, rivalLine);
            hudPresenter?.RenderState(session, session.GetRevealedProbabilities());

            if (studioPresentation != null)
            {
                studioPresentation.PlayDuelFeedback(report, OnDuelPresentationFinished);
            }
            else
            {
                OnDuelPresentationFinished();
            }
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
            else
            {
                hudPresenter?.RenderState(session, session.GetRevealedProbabilities());
                hudPresenter?.SetActionsInteractable(true);
            }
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
