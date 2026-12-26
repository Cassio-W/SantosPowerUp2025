using System;
using System.Collections;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Presentation;
using Mandato.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Contextos de interação do menu inicial (MenuV2).
    /// Segue a diretriz de contextos de interação (contextos-interacao-e-setores.md).
    /// </summary>
    public enum MenuInteractionContext
    {
        MainMenuOverview,   // Visão ampla do menu principal: UI 2D (Jogar, Créditos, Sair) ativa.
        CharacterSelect,    // Câmera focada na telinha 3D: carrossel e botões de seleção de personagem ativos.
        Transitioning       // Câmera em movimento: inputs de navegação bloqueados.
    }

    /// <summary>
    /// Orquestra o fluxo e os contextos de interação no MenuV2.
    /// Todos os objetos 3D permanecem permanentemente ativos no cenário (cenário contínuo e diegético).
    /// Apenas a UI 2D do menu principal é ocultada/exibida durante as transições de câmera.
    /// Controla a interatividade e as animações de clique dos botões físicos 3D da urna.
    /// </summary>
    public class MenuCharacterSelectCoordinator : MonoBehaviour
    {
        [Header("Câmera & Contexto")]
        [Tooltip("Anchor de posição/rotação da câmera focando na telinha de seleção.")]
        [SerializeField] private Transform characterSelectCameraAnchor;
        [SerializeField] private float cameraTravelDuration = 1.0f;
        [SerializeField] private AnimationCurve cameraCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Visibilidade da UI 2D")]
        [Tooltip("GameObjects ou presenters da UI do menu principal a serem ocultados na seleção.")]
        [SerializeField] private List<GameObject> menuUIObjects = new List<GameObject>();
        [SerializeField] private MainMenuPresenter mainMenuPresenter;

        [Header("Bypass de Seleção de Personagem (Debug / Quick Start)")]
        [Tooltip("Se ativado, ao clicar em Jogar ignora a tela da urna e vai diretamente para o jogo com o personagem padrão.")]
        [SerializeField] private bool bypassCharacterSelection = false;
        [Tooltip("ID do personagem padrão caso a seleção esteja desativada (padrão: 1 = Senhor Centrão).")]
        [SerializeField] private string defaultCharacterId = "1";

        [Header("Fila de Eleitores (Menu)")]
        [SerializeField] private MenuVoterQueuePresentation voterQueue;

        [Header("Efeitos da Câmera do Menu")]
        [Tooltip("Se desativado, remove rotação contínua da câmera e blur (Depth of Field) no menu inicial.")]
        [SerializeField] private bool enableOverviewCameraEffects = false;
        [Tooltip("Script CameraMenu que gira a câmera no menu inicial. Usado apenas se enableOverviewCameraEffects estiver ativo.")]
        [SerializeField] private CameraMenu cameraRotationScript;
        [Tooltip("Volume de pós-processamento com Depth of Field (borrado). Usado apenas se enableOverviewCameraEffects estiver ativo.")]
        [SerializeField] private UnityEngine.Rendering.Volume depthOfFieldVolume;

        [Header("Personagens Disponíveis")]
        [SerializeField] private List<CharacterDefinition> availableCharacters = new List<CharacterDefinition>();

        [Header("Apresentador UI Toolkit da Telinha 3D")]
        [SerializeField] private CharacterSelectionUIPresenter uiPresenter;

        [Header("Botões Físicos 3D da Urna (Opcional - Auto-detectado se vazio)")]
        [SerializeField] private MenuPhysicalButton3D buttonUp;
        [SerializeField] private MenuPhysicalButton3D buttonDown;
        [SerializeField] private MenuPhysicalButton3D buttonConfirm;
        [SerializeField] private MenuPhysicalButton3D buttonBack;
        [SerializeField] private List<MenuPhysicalButton3D> physicalButtons = new List<MenuPhysicalButton3D>();

        [Header("Áudio e Transição de Confirmação")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip confirmSound;
        [Range(0f, 1f)] [SerializeField] private float confirmSoundVolume = 0.9f;
        [Tooltip("Delay em segundos antes de carregar a cena de gameplay para permitir a reprodução do áudio e feedback do clique.")]
        [SerializeField] private float confirmDelay = 0.55f;

        [Header("Cena de Gameplay")]
        [SerializeField] private string gameplaySceneName = "JogoV2";

        private Camera _camera;
        private Vector3 _menuCameraPosition;
        private Quaternion _menuCameraRotation;
        private float _menuCameraFov;
        private Coroutine _cameraMoveCoroutine;
        private Coroutine _confirmCoroutine;
        private bool _isConfirming = false;
        private WorldSpaceUIInteraction _screenInteraction;
        private float _lastConfirmSoundTime = -1f;

        public MenuInteractionContext CurrentContext { get; private set; } = MenuInteractionContext.MainMenuOverview;
        public bool IsInCharacterSelect => CurrentContext == MenuInteractionContext.CharacterSelect;
        public AudioClip ConfirmSound { get => confirmSound; set => confirmSound = value; }
        public float ConfirmDelay { get => confirmDelay; set => confirmDelay = value; }
        public bool BypassCharacterSelection { get => bypassCharacterSelection; set => bypassCharacterSelection = value; }
        public string DefaultCharacterId { get => defaultCharacterId; set => defaultCharacterId = value; }
        public MenuVoterQueuePresentation VoterQueue { get => voterQueue; set => voterQueue = value; }
        public CameraMenu CameraRotationScript { get => cameraRotationScript; set => cameraRotationScript = value; }
        public UnityEngine.Rendering.Volume DepthOfFieldVolume { get => depthOfFieldVolume; set => depthOfFieldVolume = value; }

        public event Action<MenuInteractionContext, MenuInteractionContext> OnContextChanged;

        private void Awake()
        {
            _camera = Camera.main;
            if (mainMenuPresenter == null)
            {
                mainMenuPresenter = FindFirstObjectByType<MainMenuPresenter>();
            }

            if (voterQueue == null)
            {
                voterQueue = FindFirstObjectByType<MenuVoterQueuePresentation>();
            }

            if (enableOverviewCameraEffects)
            {
                if (cameraRotationScript == null)
                {
                    cameraRotationScript = FindFirstObjectByType<CameraMenu>();
                    if (cameraRotationScript == null && _camera != null)
                    {
                        cameraRotationScript = _camera.GetComponent<CameraMenu>();
                    }
                }

                if (depthOfFieldVolume == null)
                {
                    var volumes = FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None);
                    foreach (var v in volumes)
                    {
                        if (v == null || v.sharedProfile == null || v.sharedProfile.components == null) continue;
                        foreach (var comp in v.sharedProfile.components)
                        {
                            if (comp != null && comp.GetType().Name.Contains("DepthOfField"))
                            {
                                depthOfFieldVolume = v;
                                break;
                            }
                        }
                        if (depthOfFieldVolume != null) break;
                    }
                }
            }

            EnsureAudioSource();

            FindAndBindPhysicalButtons();
            EnsureScreenInteraction();
        }

        /// <summary>
        /// A telinha da urna é uma UI em RenderTexture num objeto 3D: o hover vem do raycast
        /// (WorldSpaceUIInteraction), nunca do mouse de tela. Só fica ativa no contexto CharacterSelect.
        /// </summary>
        private void EnsureScreenInteraction()
        {
            if (uiPresenter == null) return;

            var screenRenderer = uiPresenter.ScreenRenderer;
            var host = screenRenderer != null ? screenRenderer.gameObject : uiPresenter.gameObject;

            _screenInteraction = host.GetComponent<WorldSpaceUIInteraction>();
            if (_screenInteraction == null)
            {
                _screenInteraction = host.AddComponent<WorldSpaceUIInteraction>();
            }

            _screenInteraction.enabled = CurrentContext == MenuInteractionContext.CharacterSelect;
        }

        private void Start()
        {
            if (_camera != null)
            {
                _menuCameraPosition = _camera.transform.position;
                _menuCameraRotation = _camera.transform.rotation;
                _menuCameraFov = _camera.fieldOfView;
            }

            // Inicializa a telinha 3D no mundo com os personagens desde o início
            if (uiPresenter != null && availableCharacters != null && availableCharacters.Count > 0)
            {
                uiPresenter.Initialize(availableCharacters);
                uiPresenter.SetInteractable(CurrentContext == MenuInteractionContext.CharacterSelect);
            }

            // Garante que os efeitos de câmera (giro e blur) fiquem desativados quando configurados como off
            if (!enableOverviewCameraEffects)
            {
                SetOverviewEffectsActive(false);
            }

            // Garante que os botões físicos 3D comecem desabilitados para interação no menu inicial
            SetPhysicalButtonsInteractable(false);
        }

        private void Update()
        {
            // Roteamento central de comandos de teclado conforme o contexto ativo (Regra 5)
            if (CurrentContext == MenuInteractionContext.CharacterSelect)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (buttonBack != null) buttonBack.AnimateClick();
                    ExitCharacterSelect();
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    if (buttonConfirm != null) buttonConfirm.AnimateClick();
                    ConfirmSelection();
                }
                else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
                {
                    if (buttonUp != null) buttonUp.AnimateClick();
                    NavigateUp();
                }
                else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                {
                    if (buttonDown != null) buttonDown.AnimateClick();
                    NavigateDown();
                }
            }
        }

        /// <summary>
        /// Localiza e associa os botões físicos 3D da cena caso não estejam vinculados no Inspector.
        /// </summary>
        private void FindAndBindPhysicalButtons()
        {
            if (physicalButtons == null)
            {
                physicalButtons = new List<MenuPhysicalButton3D>();
            }

            if (physicalButtons.Count == 0)
            {
                var found = FindObjectsByType<MenuPhysicalButton3D>(FindObjectsSortMode.None);
                if (found != null)
                {
                    physicalButtons.AddRange(found);
                }
            }

            foreach (var btn in physicalButtons)
            {
                if (btn == null) continue;

                // Tenta associar com base no nome do GameObject ou características
                string btnName = btn.gameObject.name.ToLowerInvariant();
                if (buttonUp == null && (btnName.Contains("up") || btnName.Contains("cima") || btnName.Contains("prev") || btnName.Contains("laranja") || btnName.Contains("corrige") || btnName.Contains("869")))
                {
                    buttonUp = btn;
                }
                else if (buttonDown == null && (btnName.Contains("down") || btnName.Contains("baixo") || btnName.Contains("next") || btnName.Contains("amarelo") || btnName.Contains("branco") || btnName.Contains("870")))
                {
                    buttonDown = btn;
                }
                else if (buttonConfirm == null && (btnName.Contains("confirm") || btnName.Contains("verde") || btnName.Contains("enter") || btnName.Contains("confirma") || btnName.Contains("868")))
                {
                    buttonConfirm = btn;
                }
                else if (buttonBack == null && (btnName.Contains("back") || btnName.Contains("cancel") || btnName.Contains("vermelho") || btnName.Contains("esc") || btnName.Contains("sair") || btnName.Contains("867")))
                {
                    buttonBack = btn;
                }
            }
        }

        /// <summary>
        /// Define a interatividade de todos os botões físicos da urna.
        /// </summary>
        private void SetPhysicalButtonsInteractable(bool interactable)
        {
            if (physicalButtons == null) return;

            foreach (var btn in physicalButtons)
            {
                if (btn != null)
                {
                    btn.SetInteractable(interactable);
                }
            }
        }

        /// <summary>
        /// Altera o contexto de interação do menu de forma declarativa e centralizada.
        /// </summary>
        public void SetContext(MenuInteractionContext newContext)
        {
            if (CurrentContext == newContext) return;

            var oldContext = CurrentContext;
            CurrentContext = newContext;

            // Gating por contexto: fora de CharacterSelect a telinha ignora hover/clique.
            if (_screenInteraction != null)
            {
                _screenInteraction.enabled = newContext == MenuInteractionContext.CharacterSelect;
            }

            if (uiPresenter != null)
            {
                uiPresenter.SetInteractable(newContext == MenuInteractionContext.CharacterSelect);
            }

            OnContextChanged?.Invoke(newContext, oldContext);
        }

        /// <summary>
        /// Chamado ao clicar em "Jogar".
        /// Se o bypass estiver ativo, vai diretamente para o jogo com o personagem padrão (Senhor Centrão, id=1).
        /// Caso contrário, transiciona para CharacterSelect: desativa o giro da câmera e o blur (DOF), oculta a UI 2D e move a câmera para a urna.
        /// </summary>
        public void EnterCharacterSelect()
        {
            if (CurrentContext != MenuInteractionContext.MainMenuOverview) return;

            // Opção no Inspector para desativar a seleção e ir direto para o jogo com o personagem default
            if (bypassCharacterSelection)
            {
                CharacterSelectionPersistence.Save(defaultCharacterId);
                if (!string.IsNullOrEmpty(gameplaySceneName) && Application.isPlaying)
                {
                    SceneManager.LoadScene(gameplaySceneName);
                }
                return;
            }

            SetContext(MenuInteractionContext.Transitioning);
            SetPhysicalButtonsInteractable(false);

            // Desativa o script de giro da câmera e o volume com Depth of Field (blur)
            SetOverviewEffectsActive(false);

            // 1. Oculta apenas a UI 2D do Menu Principal
            SetMainMenuUIVisible(false);

            // 2. Garante que o carrossel da telinha está atualizado
            if (uiPresenter != null && availableCharacters != null && availableCharacters.Count > 0)
            {
                uiPresenter.Initialize(availableCharacters);
            }

            // 3. Avança a fila de NPCs e acompanha o primeiro até a urna; ao chegar, foca na telinha
            if (voterQueue != null && voterQueue.HasVoters && _camera != null && characterSelectCameraAnchor != null)
            {
                voterQueue.PlayQueueAdvanceSequence(
                    _camera,
                    characterSelectCameraAnchor,
                    _menuCameraFov,
                    cameraTravelDuration,
                    cameraCurve,
                    onComplete: () =>
                    {
                        SetContext(MenuInteractionContext.CharacterSelect);
                        SetPhysicalButtonsInteractable(true);
                    });
            }
            else if (characterSelectCameraAnchor != null)
            {
                MoveCameraTo(
                    characterSelectCameraAnchor.position,
                    characterSelectCameraAnchor.rotation,
                    _menuCameraFov,
                    cameraTravelDuration,
                    onComplete: () =>
                    {
                        SetContext(MenuInteractionContext.CharacterSelect);
                        SetPhysicalButtonsInteractable(true);
                    });
            }
            else
            {
                SetContext(MenuInteractionContext.CharacterSelect);
                SetPhysicalButtonsInteractable(true);
            }
        }

        /// <summary>
        /// Chamado ao clicar no botão físico 3D "Voltar/Cancelar" ou pressionar ESC.
        /// Transiciona de volta para MainMenuOverview: retorna a câmera, reativa a UI 2D do menu e reativa o giro e o blur (DOF).
        /// </summary>
        public void ExitCharacterSelect()
        {
            if (CurrentContext != MenuInteractionContext.CharacterSelect) return;

            SetContext(MenuInteractionContext.Transitioning);
            SetPhysicalButtonsInteractable(false);

            // Reseta a fila para as posições iniciais enquanto a câmera ainda está voltada para a urna
            if (voterQueue != null)
            {
                voterQueue.ResetQueueImmediate();
            }

            // Retorna a câmera para a posição original do menu
            MoveCameraTo(_menuCameraPosition, _menuCameraRotation, _menuCameraFov, cameraTravelDuration,
                onComplete: () =>
                {
                    // Reativa a UI 2D do Menu Principal e os efeitos da câmera (se habilitados)
                    SetMainMenuUIVisible(true);
                    SetOverviewEffectsActive(true);
                    SetContext(MenuInteractionContext.MainMenuOverview);
                });
        }

        /// <summary>
        /// Ativa ou desativa os efeitos visuais do menu inicial (script de rotação contínua e volume de Depth of Field).
        /// </summary>
        public void SetOverviewEffectsActive(bool active)
        {
            if (!enableOverviewCameraEffects)
            {
                active = false;
            }

            if (cameraRotationScript != null)
            {
                cameraRotationScript.enabled = active;
            }

            if (depthOfFieldVolume != null)
            {
                depthOfFieldVolume.enabled = active;
            }
        }

        /// <summary>
        /// Chamado ao clicar no botão físico 3D "Confirmar" ou pressionar Enter.
        /// Salva o personagem escolhido, toca o som de confirmação e carrega a cena de gameplay após um breve delay.
        /// </summary>
        public void ConfirmSelection()
        {
            if (CurrentContext != MenuInteractionContext.CharacterSelect || _isConfirming) return;
            if (uiPresenter == null) return;

            _isConfirming = true;
            SetContext(MenuInteractionContext.Transitioning);
            SetPhysicalButtonsInteractable(false);

            var selected = uiPresenter.CurrentCharacter;
            if (selected != null)
            {
                string idToSave = !string.IsNullOrEmpty(selected.id) ? selected.id : selected.name;
                CharacterSelectionPersistence.Save(idToSave);
                Debug.Log($"[MenuCharacterSelectCoordinator] ✅ Personagem salvo para a partida: {selected.displayName} (ID/Asset: '{idToSave}')");
            }
            else
            {
                Debug.LogWarning("[MenuCharacterSelectCoordinator] ⚠️ Nenhum personagem retornado por uiPresenter.CurrentCharacter ao confirmar.");
            }

            PlayConfirmSound();

            if (!string.IsNullOrEmpty(gameplaySceneName))
            {
                if (_confirmCoroutine != null) StopCoroutine(_confirmCoroutine);
                _confirmCoroutine = StartCoroutine(ConfirmAndLoadSceneRoutine());
            }
        }

        private IEnumerator ConfirmAndLoadSceneRoutine()
        {
            if (confirmDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(confirmDelay);
            }

            SceneManager.LoadScene(gameplaySceneName);
        }

        public void PlayConfirmSound()
        {
            if (confirmSound == null) return;
            if (Time.unscaledTime - _lastConfirmSoundTime < 0.1f) return;
            _lastConfirmSoundTime = Time.unscaledTime;

            EnsureAudioSource();
            if (audioSource != null)
            {
                audioSource.PlayOneShot(confirmSound, confirmSoundVolume);
            }
        }

        public void EnsureAudioSource()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>() ?? GetComponentInChildren<AudioSource>();
            }

            if (audioSource == null && gameObject != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
        }

        /// <summary>Navega para o personagem anterior (slot de cima).</summary>
        public void NavigateUp()
        {
            if (CurrentContext != MenuInteractionContext.CharacterSelect || uiPresenter == null) return;
            uiPresenter.NavigateUp();
        }

        /// <summary>Navega para o próximo personagem (slot de baixo).</summary>
        public void NavigateDown()
        {
            if (CurrentContext != MenuInteractionContext.CharacterSelect || uiPresenter == null) return;
            uiPresenter.NavigateDown();
        }

        private void SetMainMenuUIVisible(bool visible)
        {
            if (mainMenuPresenter != null)
            {
                mainMenuPresenter.SetMenuVisible(visible);
            }

            foreach (var go in menuUIObjects)
            {
                if (go != null) go.SetActive(visible);
            }
        }

        // ── Movimentação Suave de Câmera ────────────────────────────

        private void MoveCameraTo(Vector3 targetPos, Quaternion targetRot, float targetFov, float duration, Action onComplete = null)
        {
            if (_cameraMoveCoroutine != null)
            {
                StopCoroutine(_cameraMoveCoroutine);
            }

            _cameraMoveCoroutine = StartCoroutine(CameraTransitionRoutine(targetPos, targetRot, targetFov, duration, onComplete));
        }

        private IEnumerator CameraTransitionRoutine(Vector3 targetPos, Quaternion targetRot, float targetFov, float duration, Action onComplete)
        {
            if (_camera == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            Transform camTransform = _camera.transform;
            Vector3 startPos = camTransform.position;
            Quaternion startRot = camTransform.rotation;
            float startFov = _camera.fieldOfView;

            float elapsed = 0f;
            duration = Mathf.Max(duration, 0.01f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float curveT = cameraCurve != null ? cameraCurve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

                camTransform.position = Vector3.Lerp(startPos, targetPos, curveT);
                camTransform.rotation = Quaternion.Slerp(startRot, targetRot, curveT);
                _camera.fieldOfView = Mathf.Lerp(startFov, targetFov, curveT);

                yield return null;
            }

            camTransform.position = targetPos;
            camTransform.rotation = targetRot;
            _camera.fieldOfView = targetFov;
            _cameraMoveCoroutine = null;

            onComplete?.Invoke();
        }
    }
}
