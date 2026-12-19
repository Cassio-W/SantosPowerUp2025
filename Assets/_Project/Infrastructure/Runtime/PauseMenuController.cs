using System;
using Mandato.Core;
using Mandato.Presentation;
using Mandato.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Orquestra o Menu de Pausa (ESC) de forma persistente em todas as cenas de gameplay e eventos
    /// (JogoV2, Event_ElectionDebate, JantarEvento e futuras cenas de jogo).
    /// Executa antes dos scripts padrão ([DefaultExecutionOrder(-100)]) para consumir ESC com prioridade
    /// e impedir que outros sistemas processem o mesmo frame.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PauseMenuController : MonoBehaviour
    {
        public static PauseMenuController Instance { get; private set; }

        [Header("Cenas")]
        [SerializeField] private string mainMenuSceneName = "MenuV2";
        [SerializeField] private string[] excludedMenuScenes = { "MenuV2", "Menu 1" };

        [Header("Apresentação")]
        [SerializeField] private PauseMenuPresenter presenter;

        private float previousTimeScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;

            var existing = FindFirstObjectByType<PauseMenuController>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("[PauseMenu]");
            DontDestroyOnLoad(go);
            var pausePresenter = go.AddComponent<PauseMenuPresenter>();
            var controller = go.AddComponent<PauseMenuController>();
            controller.presenter = pausePresenter;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (presenter == null)
            {
                presenter = GetComponent<PauseMenuPresenter>() ?? gameObject.AddComponent<PauseMenuPresenter>();
            }
        }

        private void OnEnable()
        {
            if (presenter != null)
            {
                presenter.OnResumeRequested -= HandleResumeRequested;
                presenter.OnResumeRequested += HandleResumeRequested;
                presenter.OnReturnToMenuRequested -= HandleReturnToMenuRequested;
                presenter.OnReturnToMenuRequested += HandleReturnToMenuRequested;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        }

        private void OnDisable()
        {
            if (presenter != null)
            {
                presenter.OnResumeRequested -= HandleResumeRequested;
                presenter.OnReturnToMenuRequested -= HandleReturnToMenuRequested;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
                GamePauseState.Reset();
                Instance = null;
            }
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;

            if (presenter != null && presenter.IsOpen)
            {
                Resume(fromEscape: true);
            }
            else if (CanOpenPauseMenu())
            {
                Pause(fromEscape: true);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && IsExcludedMenuScene(scene.name))
            {
                ForceCloseAndReset();
            }
        }

        private void HandleActiveSceneChanged(Scene oldScene, Scene newScene)
        {
            if (IsExcludedMenuScene(newScene.name))
            {
                ForceCloseAndReset();
            }
        }

        private void ForceCloseAndReset()
        {
            if (presenter != null)
            {
                presenter.Hide();
            }
            Time.timeScale = 1f;
            previousTimeScale = 1f;
            GamePauseState.Reset();
        }

        private bool IsExcludedMenuScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || excludedMenuScenes == null) return false;

            for (int i = 0; i < excludedMenuScenes.Length; i++)
            {
                if (string.Equals(sceneName, excludedMenuScenes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private bool CanOpenPauseMenu()
        {
            var activeScene = SceneManager.GetActiveScene();
            if (IsExcludedMenuScene(activeScene.name))
                return false;

            // Se a câmera estiver focada em PC, Papel, Calendário ou NPC, ESC deve primeiro desfocar
            if (CameraFocusManager.Instance != null && CameraFocusManager.Instance.HasActiveFocus)
                return false;

            // Se o Flip-Phone estiver aberto, ESC deve primeiro fechá-lo
            var phones = FindObjectsByType<FlipPhonePresenter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < phones.Length; i++)
            {
                if (phones[i] != null && phones[i].IsOpen)
                    return false;
            }

            // Se a tela final de Vitória/Derrota estiver visível, não abre pausa por cima
            var endScreens = FindObjectsByType<EndScreenPresenter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < endScreens.Length; i++)
            {
                if (endScreens[i] != null && endScreens[i].IsVisible)
                    return false;
            }

            // Se um evento interativo (ex.: Festa Corporativa) estiver com sub-foco ativo (conversa com NPC), ESC cancela a conversa primeiro
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IPartyEventController party && party.HasActiveSubFocus)
                    return false;
            }

            return true;
        }

        public void Pause(bool fromEscape = false)
        {
            if (presenter == null) return;

            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            GamePauseState.SetPaused(true);

            if (fromEscape)
            {
                GamePauseState.MarkEscapeConsumed(Time.frameCount);
            }

            presenter.Show();
        }

        public void Resume(bool fromEscape = false)
        {
            if (presenter != null)
            {
                presenter.Hide();
            }

            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            GamePauseState.SetPaused(false);

            if (fromEscape)
            {
                GamePauseState.MarkEscapeConsumed(Time.frameCount);
            }
        }

        public void ReturnToMenu()
        {
            if (presenter != null)
            {
                presenter.Hide();
            }

            Time.timeScale = 1f;
            previousTimeScale = 1f;
            GamePauseState.Reset();

            var coordinator = FindFirstObjectByType<RunFlowCoordinator>();
            if (coordinator != null)
            {
                coordinator.ReturnToMenu();
                return;
            }

            if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.isPlaying)
            {
                SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
            }
        }

        private void HandleResumeRequested() => Resume(fromEscape: false);
        private void HandleReturnToMenuRequested() => ReturnToMenu();
    }
}
