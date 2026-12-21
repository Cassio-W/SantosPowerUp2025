using System;
using System.Collections;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Presentation;
using Mandato.Run;
using Mandato.UI;
using UnityEngine;
using UnityEngine.AI;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Configuração individual de cada passo/texto do tutorial.
    /// Permite customizar o ScriptableObject da carta, a animação do NPC e o foco da câmera em cada diálogo.
    /// </summary>
    [Serializable]
    public class TutorialStepConfig
    {
        [Tooltip("ScriptableObject da Carta de Tutorial (CardDefinition) correspondente a este passo.")]
        public CardDefinition card;

        [Tooltip("Texto de diálogo direto para este passo (usado quando não há CardDefinition ou para sobrescrever o texto da carta).")]
        [TextArea(2, 5)]
        public string dialogueText = "";

        [Header("--- Animação do NPC ---")]
        [Tooltip("Nome do estado ou parâmetro no Animator do NPC (ex: 'Conversando', 'Apontando', 'Idle'). Deixe vazio para manter a animação atual.")]
        public string npcAnimationState = "";

        [Tooltip("Tempo de espera opcional após disparar a animação.")]
        public float animationDelay = 0f;

        [Header("--- Foco da Câmera ---")]
        [Tooltip("Ponto de foco da câmera para este texto (Transform com posição e rotação desejadas).")]
        public Transform cameraFocusPoint;

        [Tooltip("Objeto interativo da cena a ser focado pela câmera (opcional, estilo FocusableObject).")]
        public FocusableObject focusableTarget;

        [Tooltip("Campo de Visão (FOV) da câmera neste passo (-1 para usar o padrão).")]
        [Range(-1f, 120f)]
        public float targetCameraFov = -1f;

        [Tooltip("Duração da transição da câmera em segundos (-1 para usar o padrão).")]
        public float cameraTransitionDuration = -1f;

        [Tooltip("Se ativo, habilita o efeito de pós-processamento de foco / blur de borda da câmera.")]
        public bool enableCameraEffect = false;

        [Tooltip("Sobrescreve o uso de typewriter neste passo (-1 usa o padrão do TutorialManager, 0 desativa, 1 ativa).")]
        public int overrideTypewriter = -1;

        public string GetDialogueText()
        {
            if (!string.IsNullOrWhiteSpace(dialogueText))
                return dialogueText;

            if (card != null)
                return !string.IsNullOrEmpty(card.FormattedDescription) ? card.FormattedDescription : card.description;

            return string.Empty;
        }
    }

    /// <summary>
    /// Gerenciador dedicado do fluxo de Tutorial do MANDATO.
    /// Instancia um NPC específico, comanda a caminhada até a mesa, sincroniza animações e
    /// foco de câmera para cada texto do tutorial, e comanda a saída do NPC ao finalizar.
    /// </summary>
    [DisallowMultipleComponent]
    public class TutorialManager : MonoBehaviour
    {
        [Header("--- Ativação do Tutorial ---")]
        [Tooltip("Se verdadeiro, o tutorial será executado no início da partida.")]
        [SerializeField] private bool playTutorial = true;

        [Header("--- NPC 3D do Tutorial ---")]
        [Tooltip("Nome do NPC do tutorial exibido no balão de fala (badge do interlocutor).")]
        [SerializeField] private string tutorialNpcName = "Secretário";

        [Tooltip("Prefab do NPC exclusivo que será instanciado no tutorial.")]
        [SerializeField] private GameObject tutorialNpcPrefab;

        [Tooltip("Ponto de spawn inicial do NPC do tutorial (ex: porta).")]
        [SerializeField] private Transform spawnPoint;

        [Tooltip("Ponto de destino do NPC na mesa.")]
        [SerializeField] private Transform tableTargetPoint;

        [Tooltip("Ponto de saída do NPC ao término do tutorial.")]
        [SerializeField] private Transform exitTargetPoint;

        [Header("--- Posições de Fallback ---")]
        [SerializeField] private Vector3 fallbackSpawnPosition = new Vector3(5.85f, 0f, 3.65f);
        [SerializeField] private Vector3 fallbackTablePosition = new Vector3(0f, 0f, -1.5f);
        [SerializeField] private Vector3 fallbackExitPosition = new Vector3(5.85f, 0f, 3.65f);

        [Header("--- Animações Globais do Tutorial ---")]
        [Tooltip("Animação opcional tocada assim que o NPC chega na mesa (deixe vazio se não houver).")]
        [SerializeField] private string arrivalAnimation = "";

        [Tooltip("Animação tocada durante a caminhada de saída.")]
        [SerializeField] private string exitAnimation = "Walk";

        [Tooltip("Tempo limite máximo de espera da caminhada até a mesa em segundos.")]
        [SerializeField] private float walkArrivalTimeout = 15f;

        [Tooltip("Tempo limite máximo de espera da caminhada até a saída em segundos.")]
        [SerializeField] private float exitTimeout = 12f;

        [Header("--- Passos e Diálogos do Tutorial ---")]
        [Tooltip("Lista de configurações de animação e câmera para cada texto/carta de tutorial.")]
        [SerializeField] private List<TutorialStepConfig> stepConfigurations = new List<TutorialStepConfig>();

        [Header("--- Tutorial da Campanha Eleitoral (Ano 4 / 2029) ---")]
        [Tooltip("Se verdadeiro, o tutorial da Campanha Eleitoral será executado pelo NPC do tutorial no início de 2029.")]
        [SerializeField] private bool playCampaignTutorial = true;

        [Tooltip("Nome exibido no balão durante o tutorial de campanha (deixe vazio para usar o mesmo TutorialNpcName).")]
        [SerializeField] private string campaignNpcName = "";

        [Tooltip("Passos ordenados do tutorial de campanha (textos, animações do NPC e ângulos de câmera). Se vazio, usa passos padrão de fallback.")]
        [SerializeField] private List<TutorialStepConfig> campaignStepConfigurations = new List<TutorialStepConfig>();

        [Header("--- Efeito de Digitação (Typewriter) ---")]
        [Tooltip("Se ativo, o balão de fala do tutorial exibe o texto com efeito de digitação (typewriter).")]
        [SerializeField] private bool useTypewriter = true;

        [Tooltip("Velocidade do typewriter em caracteres por segundo (0 para usar a velocidade padrão do balão).")]
        [SerializeField] private float typewriterCharactersPerSecond = 45f;

        [Header("--- Apresentadores e UI ---")]
        [SerializeField] private NpcSpeechBubblePresenter speechBubble;
        [SerializeField] private CameraFocusManager cameraFocusManager;
        [SerializeField] private PaperDocumentPresenter paperPresenter;
        [SerializeField] private DecisionOverlayPresenter decisionOverlay;

        private RunStateMachine stateMachine;
        private RunCatalog catalog;
        private UIModalCoordinator modalCoordinator;

        private GameObject activeNpcGameObject;
        private INpcController activeNpcController;
        private Animator activeNpcAnimator;

        private enum TutorialMode
        {
            None,
            Initial,
            Campaign
        }

        private int currentStepIndex = 0;
        private bool isTutorialActive = false;
        private bool isNpcAtTable = false;
        private TutorialMode activeMode = TutorialMode.None;
        private List<TutorialStepConfig> activeCampaignSteps;
        private CardDefinition activeCampaignTriggerCard;
        private string defaultTutorialSpeaker = "Secretário";
        private Coroutine activeTutorialRoutine;

        public string TutorialNpcName
        {
            get => tutorialNpcName;
            set => tutorialNpcName = value;
        }

        public bool PlayTutorial
        {
            get => playTutorial;
            set => playTutorial = value;
        }

        public bool PlayCampaignTutorial
        {
            get => playCampaignTutorial;
            set => playCampaignTutorial = value;
        }

        public string CampaignNpcName
        {
            get => campaignNpcName;
            set => campaignNpcName = value;
        }

        public bool IsTutorialActive => isTutorialActive;
        public bool IsCampaignTutorialActive => isTutorialActive && activeMode == TutorialMode.Campaign;
        public int CurrentStepIndex => currentStepIndex;
        public NpcSpeechBubblePresenter SpeechBubble => speechBubble;
        public GameObject ActiveNpcGameObject => activeNpcGameObject;
        public List<TutorialStepConfig> StepConfigurations => stepConfigurations;
        public List<TutorialStepConfig> CampaignStepConfigurations => campaignStepConfigurations;

        public bool UseTypewriter
        {
            get => useTypewriter;
            set => useTypewriter = value;
        }

        public float TypewriterCharactersPerSecond
        {
            get => typewriterCharactersPerSecond;
            set => typewriterCharactersPerSecond = value;
        }

        public event Action OnTutorialStarted;
        public event Action<CardDefinition, int> OnTutorialStepStarted;
        public event Action<int> OnTutorialStepCompleted;
        public event Action OnTutorialFinished;
        public event Action OnCampaignTutorialStarted;
        public event Action<int> OnCampaignTutorialStepStarted;
        public event Action OnCampaignTutorialFinished;

        private void Awake()
        {
            if (speechBubble == null)
            {
                speechBubble = FindFirstObjectByType<NpcSpeechBubblePresenter>(FindObjectsInactive.Include);
            }
            if (speechBubble != null)
            {
                speechBubble.Hide();
            }
        }

        public void Initialize(
            RunStateMachine stateMachine,
            RunCatalog catalog,
            NpcSpeechBubblePresenter speechBubble = null,
            PaperDocumentPresenter paperPresenter = null,
            DecisionOverlayPresenter decisionOverlay = null,
            CameraFocusManager cameraFocus = null,
            UIModalCoordinator modalCoordinator = null)
        {
            this.stateMachine = stateMachine;
            this.catalog = catalog;
            this.modalCoordinator = modalCoordinator;

            if (speechBubble != null) this.speechBubble = speechBubble;
            if (paperPresenter != null) this.paperPresenter = paperPresenter;
            if (decisionOverlay != null) this.decisionOverlay = decisionOverlay;
            if (cameraFocus != null) this.cameraFocusManager = cameraFocus;

            if (this.speechBubble == null)
            {
                this.speechBubble = FindFirstObjectByType<NpcSpeechBubblePresenter>(FindObjectsInactive.Include);
            }
            if (this.cameraFocusManager == null)
            {
                this.cameraFocusManager = CameraFocusManager.Instance ?? FindFirstObjectByType<CameraFocusManager>(FindObjectsInactive.Include);
            }

            this.currentStepIndex = 0;
            this.isTutorialActive = false;
            this.isNpcAtTable = false;
            this.activeMode = TutorialMode.None;
            this.activeCampaignSteps = null;
            this.activeCampaignTriggerCard = null;

            if (this.speechBubble != null)
            {
                this.speechBubble.Hide();
                this.speechBubble.OnSpeechCompleted -= HandleSpeechCompleted;
                this.speechBubble.OnSpeechCompleted += HandleSpeechCompleted;
            }
        }

        public void SetDefaultTutorialSpeaker(string speakerName)
        {
            tutorialNpcName = speakerName;
            defaultTutorialSpeaker = speakerName;
        }

        /// <summary>
        /// Retorna a lista de CardDefinition configuradas nos passos do tutorial.
        /// </summary>
        public List<CardDefinition> GetConfiguredCards()
        {
            var list = new List<CardDefinition>();
            if (stepConfigurations != null)
            {
                foreach (var step in stepConfigurations)
                {
                    if (step != null && step.card != null && !list.Contains(step.card))
                    {
                        list.Add(step.card);
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// Verifica se a proposta é a carta-gatilho do tutorial da Campanha Eleitoral (Ano 4 / 2029).
        /// </summary>
        public bool IsCampaignTutorialCard(CardDefinition card)
        {
            return ElectionRules.IsCampaignTutorialCard(card, stateMachine?.RunState);
        }

        /// <summary>
        /// Verifica se a proposta é uma carta de tutorial inicial.
        /// </summary>
        public bool IsTutorialCard(CardDefinition card)
        {
            if (card == null) return false;

            // Carta-tutorial da Campanha Eleitoral (Ano 4) usa fluxo dedicado em PresentCampaignTutorial
            // e não deve ser misturada à fila de cartas do tutorial inicial de gabinete.
            if (IsCampaignTutorialCard(card)) return false;

            if (card.isTutorial) return true;

            if (stepConfigurations != null)
            {
                foreach (var step in stepConfigurations)
                {
                    if (step != null && step.card != null)
                    {
                        if (step.card == card || (!string.IsNullOrEmpty(step.card.id) && string.Equals(step.card.id, card.id, StringComparison.OrdinalIgnoreCase)))
                        {
                            return true;
                        }
                    }
                }
            }

            if (catalog != null && catalog.IsTutorialCardId(card.id))
            {
                return true;
            }

            return card.categoryTag.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   card.title.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   card.id.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Verifica se ainda há cartas de tutorial na fila de compras prioritárias.
        /// </summary>
        public bool HasRemainingTutorialCards()
        {
            if (stateMachine == null || stateMachine.DeckState == null) return false;

            if (stateMachine.DeckState.priorityDrawPile != null)
            {
                foreach (var cardId in stateMachine.DeckState.priorityDrawPile)
                {
                    if (catalog != null && catalog.IsTutorialCardId(cardId)) return true;
                    if (catalog != null && catalog.Cards.TryGetValue(cardId, out var c) && IsTutorialCard(c)) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Apresenta o passo do tutorial inicial. Se for o início, instancia o NPC 3D e comanda
        /// sua caminhada até a mesa antes de exibir a UI.
        /// </summary>
        public void PresentTutorialStep(CardDefinition card)
        {
            if (card == null) return;

            if (!isTutorialActive)
            {
                isTutorialActive = true;
                activeMode = TutorialMode.Initial;
                currentStepIndex = 0;
                OnTutorialStarted?.Invoke();
            }

            modalCoordinator?.SetContext(InteractionContext.TutorialStep);

            // Suprime papel 3D e botões do DecisionUI
            if (paperPresenter != null)
            {
                paperPresenter.SetPaperActive(false);
                paperPresenter.SetPaperInteractable(false);
            }

            if (decisionOverlay != null)
            {
                decisionOverlay.ClearChoices();
                decisionOverlay.SetVisible(false);
            }

            // Se o NPC ainda não foi instanciado e há prefab atribuído, comanda spawn e caminhada
            if (activeNpcGameObject == null && tutorialNpcPrefab != null && gameObject.activeInHierarchy)
            {
                if (activeTutorialRoutine != null) StopCoroutine(activeTutorialRoutine);
                activeTutorialRoutine = StartCoroutine(SpawnAndWalkToTableRoutine(card, isCampaign: false));
            }
            else
            {
                DisplayStepDirectly(card, currentStepIndex);
            }
        }

        /// <summary>
        /// Inicia o tutorial da Campanha Eleitoral (Ano 4 / 2029) usando o mesmo NPC do tutorial,
        /// balão de fala, textos ordenados, animações e ângulos de câmera configuráveis.
        /// </summary>
        public void PresentCampaignTutorial(CardDefinition triggerCard = null)
        {
            activeCampaignSteps = ResolveCampaignSteps(triggerCard);
            activeCampaignTriggerCard = triggerCard;
            activeMode = TutorialMode.Campaign;
            currentStepIndex = 0;

            if (!isTutorialActive)
            {
                isTutorialActive = true;
                OnTutorialStarted?.Invoke();
            }
            OnCampaignTutorialStarted?.Invoke();

            modalCoordinator?.SetContext(InteractionContext.TutorialStep);

            if (paperPresenter != null)
            {
                paperPresenter.SetPaperActive(false);
                paperPresenter.SetPaperInteractable(false);
            }

            if (decisionOverlay != null)
            {
                decisionOverlay.ClearChoices();
                decisionOverlay.SetVisible(false);
            }

            if (activeNpcGameObject == null && tutorialNpcPrefab != null && gameObject.activeInHierarchy)
            {
                if (activeTutorialRoutine != null) StopCoroutine(activeTutorialRoutine);
                activeTutorialRoutine = StartCoroutine(SpawnAndWalkToTableRoutine(triggerCard, isCampaign: true));
            }
            else
            {
                DisplayCampaignStepDirectly(currentStepIndex);
            }
        }

        [ContextMenu("Preencher Passos Padrão do Tutorial de Campanha")]
        public void PopulateDefaultCampaignSteps()
        {
            campaignStepConfigurations = CreateDefaultCampaignSteps();
        }

        private List<TutorialStepConfig> ResolveCampaignSteps(CardDefinition triggerCard)
        {
            var resolved = new List<TutorialStepConfig>();
            if (campaignStepConfigurations != null)
            {
                foreach (var step in campaignStepConfigurations)
                {
                    if (step != null && !string.IsNullOrWhiteSpace(step.GetDialogueText()))
                    {
                        resolved.Add(step);
                    }
                }
            }

            if (resolved.Count > 0)
                return resolved;

            return CreateDefaultCampaignSteps(triggerCard);
        }

        private static List<TutorialStepConfig> CreateDefaultCampaignSteps(CardDefinition triggerCard = null)
        {
            return new List<TutorialStepConfig>
            {
                new TutorialStepConfig
                {
                    card = triggerCard,
                    dialogueText = "Presidente, começou a Campanha Eleitoral de 2029! Seu alinhamento político está travado e cada decisão conta pela reeleição."
                },
                new TutorialStepConfig
                {
                    card = triggerCard,
                    dialogueText = "Na aba CAMPANHA 2029 do computador você vê sua Elegibilidade e converte Economia em Fundos. Cuidado: isso aumenta a Corrupção!"
                },
                new TutorialStepConfig
                {
                    card = triggerCard,
                    dialogueText = "Em Junho tem o Debate na TV contra seu rival. A campanha vai até Dezembro, e você precisa passar de 180 pontos para vencer."
                },
                new TutorialStepConfig
                {
                    card = triggerCard,
                    dialogueText = "Prepare-se para o debate e administre bem o caixa. Boa sorte na reeleição, meu Presidente!"
                }
            };
        }

        private IEnumerator SpawnAndWalkToTableRoutine(CardDefinition initialCard, bool isCampaign = false)
        {
            Vector3 spawnPos = spawnPoint != null ? spawnPoint.position : fallbackSpawnPosition;
            Quaternion spawnRot = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;
            Vector3 tablePos = tableTargetPoint != null ? tableTargetPoint.position : fallbackTablePosition;

            activeNpcGameObject = Instantiate(tutorialNpcPrefab, spawnPos, spawnRot);

            var navAgent = activeNpcGameObject.GetComponent<NavMeshAgent>();
            if (navAgent != null)
            {
                navAgent.Warp(spawnPos);
            }

            activeNpcController = activeNpcGameObject.GetComponent<INpcController>();
            activeNpcAnimator = activeNpcGameObject.GetComponent<Animator>() ?? activeNpcGameObject.GetComponentInChildren<Animator>();

            if (activeNpcController != null)
            {
                activeNpcController.SetPositions(spawnPos, tablePos);
                activeNpcController.MoveToTable();

                float elapsed = 0f;
                while (activeNpcGameObject != null && elapsed < walkArrivalTimeout)
                {
                    elapsed += Time.deltaTime;
                    if (activeNpcController.IsReadyForDismissal()) break;
                    yield return null;
                }
            }
            else
            {
                // Fallback: se não tiver INpcController, aguarda delay curto
                yield return new WaitForSeconds(0.8f);
            }

            isNpcAtTable = true;

            if (!string.IsNullOrEmpty(arrivalAnimation))
            {
                PlayAnimationOnNpc(arrivalAnimation);
            }

            yield return new WaitForSeconds(0.1f);

            if (isCampaign)
            {
                DisplayCampaignStepDirectly(currentStepIndex);
            }
            else
            {
                DisplayStepDirectly(initialCard, currentStepIndex);
            }
            activeTutorialRoutine = null;
        }

        private string ResolveSpeakerName(CardDefinition card, string overrideName = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideName))
                return overrideName;

            if (string.Equals(tutorialNpcName, "Lula", StringComparison.OrdinalIgnoreCase))
            {
                tutorialNpcName = "Secretário";
            }

            if (!string.IsNullOrWhiteSpace(tutorialNpcName))
                return tutorialNpcName;

            if (tutorialNpcPrefab != null)
                return tutorialNpcPrefab.name;

            if (card != null && !string.IsNullOrEmpty(card.title))
                return card.title;

            return defaultTutorialSpeaker;
        }

        private void DisplayStepDirectly(CardDefinition card, int stepIndex)
        {
            TutorialStepConfig config = GetStepConfig(stepIndex, card);

            // 1. Aplica animação configurada no NPC
            if (config != null && !string.IsNullOrEmpty(config.npcAnimationState))
            {
                PlayAnimationOnNpc(config.npcAnimationState);
            }

            // 2. Aplica foco de câmera configurado
            ApplyCameraFocus(config);

            // 3. Formata e exibe o balão de fala (usa o nome do NPC configurado no TutorialManager)
            string speaker = ResolveSpeakerName(card);
            string dialogue = (config != null && !string.IsNullOrWhiteSpace(config.dialogueText))
                ? config.dialogueText
                : (!string.IsNullOrEmpty(card.FormattedDescription) ? card.FormattedDescription : card.description);

            ShowSpeechBubble(speaker, dialogue, config);

            OnTutorialStepStarted?.Invoke(card, stepIndex);
        }

        private void DisplayCampaignStepDirectly(int stepIndex)
        {
            if (activeCampaignSteps == null || stepIndex < 0 || stepIndex >= activeCampaignSteps.Count)
            {
                FinishActiveTutorialSession();
                return;
            }

            TutorialStepConfig config = activeCampaignSteps[stepIndex];

            // 1. Aplica animação configurada no NPC
            if (config != null && !string.IsNullOrEmpty(config.npcAnimationState))
            {
                PlayAnimationOnNpc(config.npcAnimationState);
            }

            // 2. Aplica foco de câmera configurado
            ApplyCameraFocus(config);

            // 3. Formata e exibe o balão de fala
            string speaker = ResolveSpeakerName(config?.card ?? activeCampaignTriggerCard, campaignNpcName);
            string dialogue = config != null ? config.GetDialogueText() : string.Empty;

            ShowSpeechBubble(speaker, dialogue, config);

            OnCampaignTutorialStepStarted?.Invoke(stepIndex);
            OnTutorialStepStarted?.Invoke(config?.card ?? activeCampaignTriggerCard, stepIndex);
        }

        private void ShowSpeechBubble(string speaker, string dialogue, TutorialStepConfig config)
        {
            if (speechBubble == null) return;

            if (typewriterCharactersPerSecond > 0f)
            {
                speechBubble.CharactersPerSecond = typewriterCharactersPerSecond;
            }

            bool shouldType = useTypewriter;
            if (config != null && config.overrideTypewriter >= 0)
            {
                shouldType = config.overrideTypewriter == 1;
            }

            speechBubble.Show(speaker, dialogue, useTypewriter: shouldType);
        }

        private void ApplyCameraFocus(TutorialStepConfig config)
        {
            var cam = cameraFocusManager ?? CameraFocusManager.Instance;
            if (cam == null) return;

            if (config != null)
            {
                if (config.focusableTarget != null)
                {
                    cam.Focus(config.focusableTarget);
                    return;
                }

                if (config.cameraFocusPoint != null)
                {
                    cam.FocusPoint(
                        config.cameraFocusPoint,
                        config.targetCameraFov,
                        config.cameraTransitionDuration,
                        config.enableCameraEffect
                    );
                    return;
                }
            }

            // Se não há foco específico configurado para este passo, mantém a visão geral
            cam.Unfocus();
        }

        private void PlayAnimationOnNpc(string animationState)
        {
            if (string.IsNullOrWhiteSpace(animationState) || activeNpcGameObject == null) return;

            if (activeNpcAnimator == null)
            {
                activeNpcAnimator = activeNpcGameObject.GetComponent<Animator>() ?? activeNpcGameObject.GetComponentInChildren<Animator>();
            }

            if (activeNpcAnimator == null || activeNpcAnimator.runtimeAnimatorController == null) return;

            int stateHash = Animator.StringToHash(animationState);

            // 1. Verifica se o estado existe na layer 0 ou em qualquer outra layer do Animator
            for (int layer = 0; layer < activeNpcAnimator.layerCount; layer++)
            {
                if (activeNpcAnimator.HasState(layer, stateHash))
                {
                    activeNpcAnimator.Play(stateHash, layer, 0f);
                    return;
                }
            }

            // 2. Se não encontrou o estado, verifica se é um Trigger ou Bool no Animator
            foreach (var param in activeNpcAnimator.parameters)
            {
                if (string.Equals(param.name, animationState, StringComparison.OrdinalIgnoreCase))
                {
                    if (param.type == AnimatorControllerParameterType.Trigger)
                    {
                        activeNpcAnimator.SetTrigger(param.nameHash);
                        return;
                    }
                    else if (param.type == AnimatorControllerParameterType.Bool)
                    {
                        activeNpcAnimator.SetBool(param.nameHash, true);
                        return;
                    }
                }
            }

            Debug.LogWarning($"[TutorialManager] Estado de animação ou parâmetro '{animationState}' não encontrado no Animator do NPC.");
        }

        private TutorialStepConfig GetStepConfig(int index, CardDefinition card = null)
        {
            if (stepConfigurations != null)
            {
                // 1. Prioridade: busca por referência direta de ScriptableObject ou ID
                if (card != null)
                {
                    var match = stepConfigurations.Find(s => s != null && (s.card == card || (!string.IsNullOrEmpty(s.card?.id) && string.Equals(s.card.id, card.id, StringComparison.OrdinalIgnoreCase))));
                    if (match != null) return match;
                }

                // 2. Fallback por índice do passo na lista
                if (index >= 0 && index < stepConfigurations.Count)
                {
                    return stepConfigurations[index];
                }
            }
            return null;
        }

        /// <summary>
        /// Trata a conclusão do balão de fala (clique em Avançar ou tecla de atalho).
        /// </summary>
        private void HandleSpeechCompleted()
        {
            if (!isTutorialActive) return;

            int completedStep = currentStepIndex;
            currentStepIndex++;
            OnTutorialStepCompleted?.Invoke(completedStep);

            if (activeMode == TutorialMode.Campaign)
            {
                if (activeCampaignSteps != null && currentStepIndex < activeCampaignSteps.Count)
                {
                    DisplayCampaignStepDirectly(currentStepIndex);
                }
                else
                {
                    FinishActiveTutorialSession();
                }
                return;
            }

            if (HasRemainingTutorialCards())
            {
                // Avança para a próxima carta de tutorial
                stateMachine?.SubmitChoice(0, catalog?.Quests, catalog?.Perks);
            }
            else
            {
                FinishActiveTutorialSession();
            }
        }

        private void FinishActiveTutorialSession()
        {
            if (gameObject.activeInHierarchy && activeNpcGameObject != null)
            {
                if (activeTutorialRoutine != null) StopCoroutine(activeTutorialRoutine);
                activeTutorialRoutine = StartCoroutine(ExitAndCompleteTutorialRoutine());
            }
            else
            {
                CompleteTutorial();
                stateMachine?.SubmitChoice(0, catalog?.Quests, catalog?.Perks);
            }
        }

        private IEnumerator ExitAndCompleteTutorialRoutine()
        {
            // 1. Oculta a UI do balão de fala
            if (speechBubble != null)
            {
                speechBubble.Hide();
            }

            // 2. Retorna a câmera para a visão geral
            var cam = cameraFocusManager ?? CameraFocusManager.Instance;
            cam?.Unfocus();

            // 3. Comanda a saída do NPC
            if (activeNpcGameObject != null)
            {
                if (activeNpcController != null)
                {
                    activeNpcController.MoveToExit();

                    float elapsed = 0f;
                    while (activeNpcGameObject != null && elapsed < exitTimeout)
                    {
                        elapsed += Time.deltaTime;
                        yield return null;
                    }
                }
                else
                {
                    yield return new WaitForSeconds(0.5f);
                }

                if (activeNpcGameObject != null)
                {
                    SafeDestroy(activeNpcGameObject);
                    activeNpcGameObject = null;
                }
            }

            activeNpcController = null;
            activeNpcAnimator = null;
            isNpcAtTable = false;

            CompleteTutorial();

            // Submete a última escolha para concluir o turno do tutorial na máquina de estados
            stateMachine?.SubmitChoice(0, catalog?.Quests, catalog?.Perks);
            activeTutorialRoutine = null;
        }

        /// <summary>
        /// Finaliza a sessão de tutorial e restaura a interface para as propostas regulares.
        /// </summary>
        public void CompleteTutorial()
        {
            if (!isTutorialActive) return;

            bool wasCampaign = activeMode == TutorialMode.Campaign;

            isTutorialActive = false;
            activeMode = TutorialMode.None;
            activeCampaignSteps = null;
            activeCampaignTriggerCard = null;

            modalCoordinator?.SetContext(InteractionContext.DeskOverview);

            if (speechBubble != null)
            {
                speechBubble.Hide();
            }

            if (decisionOverlay != null)
            {
                decisionOverlay.SetVisible(true);
            }

            var cam = cameraFocusManager ?? CameraFocusManager.Instance;
            cam?.Unfocus();

            OnTutorialFinished?.Invoke();
            if (wasCampaign)
            {
                OnCampaignTutorialFinished?.Invoke();
            }
        }

        /// <summary>
        /// Força o cancelamento ou pulo do tutorial.
        /// </summary>
        public void AbortTutorial()
        {
            if (activeTutorialRoutine != null)
            {
                StopCoroutine(activeTutorialRoutine);
                activeTutorialRoutine = null;
            }

            if (activeNpcGameObject != null)
            {
                SafeDestroy(activeNpcGameObject);
                activeNpcGameObject = null;
            }

            CompleteTutorial();
        }

        private void SafeDestroy(GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private void OnDestroy()
        {
            if (speechBubble != null)
            {
                speechBubble.OnSpeechCompleted -= HandleSpeechCompleted;
            }

            if (activeNpcGameObject != null)
            {
                SafeDestroy(activeNpcGameObject);
                activeNpcGameObject = null;
            }
        }
    }
}
