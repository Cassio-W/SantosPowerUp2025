using System;
using System.Collections;
using Mandato.Run;
using UnityEngine;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Implementação de <see cref="IInteractiveEvent"/> para o Debate Presidencial (Junho / Mês 42).
    /// Carrega a cena aditiva do Estúdio de TV via <see cref="AdditiveEventSceneScope"/>,
    /// entrega o controle ao <see cref="DebateEventController"/> e devolve o <see cref="InteractiveEventResult"/>.
    /// </summary>
    public class DebateEventLauncher : MonoBehaviour, IInteractiveEvent
    {
        public const string DefaultEventId = "ElectionDebate";

        [SerializeField] private string overrideEventId = string.Empty;
        [SerializeField] private string overrideSceneName = string.Empty;

        public string EventId => !string.IsNullOrEmpty(overrideEventId) ? overrideEventId : DefaultEventId;

        private void Awake()
        {
            var registry = GetComponentInParent<InteractiveEventRegistry>()
                        ?? FindFirstObjectByType<InteractiveEventRegistry>();
            if (registry != null)
            {
                registry.Register(this);
                registry.RegisterAlias("DebateEleitoral", this);
            }
        }

        private void OnDestroy()
        {
            var registry = FindFirstObjectByType<InteractiveEventRegistry>();
            registry?.Unregister(EventId);
            registry?.Unregister("DebateEleitoral");
        }

        public void Begin(RunState runState, Action<InteractiveEventResult> onCompleted)
        {
            StartCoroutine(RunDebateRoutine(runState, onCompleted));
        }

        private IEnumerator RunDebateRoutine(RunState runState, Action<InteractiveEventResult> onCompleted)
        {
            var balance = ElectionRules.BalanceOf(runState);
            string targetScene = !string.IsNullOrEmpty(overrideSceneName)
                ? overrideSceneName
                : (!string.IsNullOrEmpty(balance.debateSceneName) ? balance.debateSceneName : "Event_ElectionDebate");

            var scope = new AdditiveEventSceneScope(gameObject);
            yield return scope.LoadAdditiveAndIsolate(targetScene);

            if (!scope.IsLoaded)
            {
                Debug.LogError(
                    $"[DebateEventLauncher] Cena do debate '{targetScene}' não carregada ou ausente no Build Settings. " +
                    "Registrando 0/5 MD3 por fallback explícito.", this);

                onCompleted?.Invoke(BuildFailedFallbackResult(balance, runState));
                yield break;
            }

            var controller = scope.FindInEventScene<IDebateEventController>();
            if (controller == null)
            {
                Debug.LogError(
                    $"[DebateEventLauncher] IDebateEventController não encontrado na cena '{targetScene}'. Abortando com fallback explícito.", this);

                yield return scope.UnloadAndRestore();
                onCompleted?.Invoke(BuildFailedFallbackResult(balance, runState));
                yield break;
            }

            InteractiveEventResult finalResult = null;
            bool isDone = false;

            controller.Initialize(runState, result =>
            {
                finalResult = result;
                isDone = true;
            });

            while (!isDone)
                yield return null;

            yield return scope.UnloadAndRestore();

            onCompleted?.Invoke(finalResult ?? BuildFailedFallbackResult(balance, runState));
        }

        private static InteractiveEventResult BuildFailedFallbackResult(Content.ElectionBalance balance, RunState runState)
        {
            int count = Math.Max(1, balance?.md3Count ?? 5);
            var rivalCfg = balance?.FindRival(runState?.election?.rivalNpcId);
            string rivalName = rivalCfg != null ? rivalCfg.GetDisplayName() : "Oposição";

            return new InteractiveEventResult
            {
                eventId = balance != null ? balance.debateEventId : DefaultEventId,
                eventTitle = "Debate Presidencial 2029",
                wasCompleted = true,
                debateMd3Results = new bool[count],
                historyNpcName = rivalName,
                historyDetails = "Debate indisponível na cena (fallback 0/5 MD3)."
            };
        }
    }
}
