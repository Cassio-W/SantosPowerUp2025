using System;
using System.Collections;
using Mandato.Content;
using Mandato.Run;
using UnityEngine;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Implementação de IInteractiveEvent para o evento Festa Corporativa.
    /// Fica na cena principal (gabinete) registrado no InteractiveEventRegistry.
    /// Responsável por carregar a cena da festa de forma aditiva via <see cref="AdditiveEventSceneScope"/>,
    /// entregar o controle ao PartyEventController e descarregá-la ao terminar.
    /// </summary>
    public class CorporatePartyLauncher : MonoBehaviour, IInteractiveEvent
    {
        [SerializeField] private CorporatePartyEventDefinition definition;

        public const string DefaultEventId = "FestaCorporativa";

        public string EventId
        {
            get
            {
                if (definition != null && !string.IsNullOrEmpty(definition.eventId))
                    return definition.eventId;
                return DefaultEventId;
            }
        }

        private void Awake()
        {
            EnsureDefinition();

            // Auto-registro no InteractiveEventRegistry da mesma cena, se presente.
            var registry = GetComponentInParent<InteractiveEventRegistry>()
                        ?? FindFirstObjectByType<InteractiveEventRegistry>();
            if (registry != null)
            {
                registry.Register(this);
                registry.RegisterAlias("FestaEvent", this);
                registry.RegisterAlias("JantarEvento", this);
            }
        }

        private void OnDestroy()
        {
            var registry = FindFirstObjectByType<InteractiveEventRegistry>();
            registry?.Unregister(EventId);
            registry?.Unregister("FestaEvent");
            registry?.Unregister("JantarEvento");
        }

        private void EnsureDefinition()
        {
            if (definition != null) return;

            definition = Resources.Load<CorporatePartyEventDefinition>("FestaEvent")
                      ?? Resources.Load<CorporatePartyEventDefinition>("CorporateParty");

#if UNITY_EDITOR
            if (definition == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CorporatePartyEventDefinition");
                if (guids != null && guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    definition = UnityEditor.AssetDatabase.LoadAssetAtPath<CorporatePartyEventDefinition>(path);
                }
            }
#endif
        }

        public void Begin(RunState runState, Action<InteractiveEventResult> onCompleted)
        {
            EnsureDefinition();

            if (definition == null)
            {
                Debug.LogError("[CorporatePartyLauncher] Sem definição configurada. Abortando evento.", this);
                onCompleted?.Invoke(new InteractiveEventResult { wasCompleted = false });
                return;
            }

            StartCoroutine(RunPartyRoutine(runState, onCompleted));
        }

        private IEnumerator RunPartyRoutine(RunState runState, Action<InteractiveEventResult> onCompleted)
        {
            string targetScene = !string.IsNullOrEmpty(definition?.sceneName) ? definition.sceneName : "JantarEvento";
            if (string.Equals(targetScene, "Event_CorporateParty", StringComparison.OrdinalIgnoreCase))
            {
                targetScene = "JantarEvento";
            }

            var scope = new AdditiveEventSceneScope(gameObject);
            yield return scope.LoadAdditiveAndIsolate(targetScene);

            if (!scope.IsLoaded)
            {
                Debug.LogError($"[CorporatePartyLauncher] Falha ao carregar a cena '{targetScene}'. Abortando.", this);
                onCompleted?.Invoke(new InteractiveEventResult { wasCompleted = false });
                yield break;
            }

            IPartyEventController controller = scope.FindInEventScene<IPartyEventController>();
            if (controller == null)
            {
                Debug.LogError($"[CorporatePartyLauncher] PartyEventController não encontrado na cena '{targetScene}'. Abortando.", this);
                yield return scope.UnloadAndRestore();
                onCompleted?.Invoke(new InteractiveEventResult { wasCompleted = false });
                yield break;
            }

            InteractiveEventResult finalResult = null;
            bool isDone = false;

            controller.Initialize(runState, definition, result =>
            {
                finalResult = result;
                isDone = true;
            });

            while (!isDone)
                yield return null;

            yield return scope.UnloadAndRestore();

            onCompleted?.Invoke(finalResult ?? new InteractiveEventResult { wasCompleted = false });
        }
    }
}
