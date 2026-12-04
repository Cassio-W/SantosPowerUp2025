using System;
using System.Collections;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Presenter do Monitor Retrô CRT 3D em UI Toolkit puro (renderizado diegeticamente no RenderTexture).
    /// Controla as barras dos 4 indicadores (Clima, Economia, Relações, População), módulo de Corrupção,
    /// animações de ghost fills, setas de variação, tremores, efeito typewriter e glitch no CRT.
    /// </summary>
    public class RetroMonitorPresenter : MonoBehaviour
    {
        [Header("Configurações do Monitor")]
        [SerializeField] private Material crtMaterial;
        [SerializeField] private float animationSpeed = 4f;
        [SerializeField] private float statsInterpolationDuration = 0.5f;
        [SerializeField] private float arrowDuration = 4.5f;
        [SerializeField] private bool triggerGlitchOnChanges = true;

        [Header("Animações de Texto (Typewriter)")]
        [SerializeField] private bool enableTypewriter = true;
        [SerializeField] private float logTypewriterSpeed = 45f;
        [SerializeField] private float situationTypewriterSpeed = 35f;
        [SerializeField] private float dateTypewriterSpeed = 30f;

        [Header("Áudio / Som (Typewriter)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip typewriterSound;
        [Range(0f, 1f)] [SerializeField] private float typewriterSoundVolume = 0.4f;
        [SerializeField] private Vector2 typewriterPitchVariation = new Vector2(0.96f, 1.04f);
        [SerializeField] private float minTypewriterSoundInterval = 0.03f;

        [Header("UI Document e Assets")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset uxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        private VisualElement root;

        // Fills e Labels dos 4 Indicadores
        private VisualElement fillNature, fillEconomy, fillRelations, fillPeople;
        private VisualElement ghostNature, ghostEconomy, ghostRelations, ghostPeople;
        private Label valueNature, valueEconomy, valueRelations, valuePeople;
        private Label arrowNature, arrowEconomy, arrowRelations, arrowPeople;
        private VisualElement deadOverlayNature, deadOverlayEconomy, deadOverlayRelations, deadOverlayPeople;
        private VisualElement appNature, appEconomy, appRelations, appPeople;

        // Corrupção
        private VisualElement fillCorruption;
        private VisualElement ghostCorruption;
        private Label valueCorruption;
        private Label arrowCorruption;

        // Header, Data & Logs
        private Label dateLabel;
        private Label situationLabel;
        private Label dynamicLogEntry;

        // Tabs & Aba de Guerra
        private const string PlayerCountryName = "BRASIL";
        private const string DefaultEnemyName = "INIMIGO";

        /// <summary>Pedido de 1 clique de investimento (+1 nível) no atributo militar informado.</summary>
        public event Action<WarAttribute> OnWarInvestmentRequested;
        public event Action OnWarSurrenderRequested;
        /// <summary>Pedido de 1 conversão de recursos (Economia → Fundos de Campanha + Corrupção).</summary>
        public event Action OnCampaignConversionRequested;

        private enum MonitorTab
        {
            Government = 0,
            War = 1,
            Election = 2
        }

        private VisualElement pcTabsContainer;
        private Button btnTabGov;
        private Button btnTabWar;
        private Button btnTabElection;
        private VisualElement mainWorkspace;
        private VisualElement warWorkspace;
        private VisualElement electionWorkspace;

        // Elementos da aba CAMPANHA 2029
        private Label electionRivalName;
        private Label electionDebateStatus;
        private Label electionScoreLabel;
        private VisualElement electionScoreFill;
        private Label electionPopVal;
        private Label electionFundsVal;
        private Label electionDebateVal;
        private Label electionCorrVal;
        private Label electionConvertStatus;
        private Button btnElectionConvert;

        private ElectionSnapshot currentElectionSnapshot = ElectionSnapshot.Inactive;
        private MonitorTab activeTab = MonitorTab.Government;
        private bool wasElectionActive = false;
        private bool wasConversionUnlocked = false;
        private bool isHoldingConvert = false;
        private float convertHoldTimer = 0f;
        private float convertRepeatTimer = 0f;
        private const float ConvertHoldDelay = 0.35f;
        private const float ConvertRepeatInterval = 0.12f;

        private Label warPcPlayerName;
        private Label warPcEnemyName;
        private Label warPcPlayerPercent;
        private Label warPcEnemyPercent;
        private VisualElement warPcPlayerFill;
        private VisualElement warPcEnemyFill;
        private Button btnWarSurrenderPc;

        // Barras de nível (4 segmentos) de Tecnologia/Tropas e barra vertical de investimentos (3 segmentos)
        private readonly List<VisualElement> warTechSegments = new List<VisualElement>();
        private readonly List<VisualElement> warTroopsSegments = new List<VisualElement>();
        private readonly List<VisualElement> warInvestSegments = new List<VisualElement>();
        private Label arrowWarTech, arrowWarTroops;
        private Button btnInvestTech, btnInvestTroops;

        private VisualElement tooltipInvestTech, tooltipInvestTroops;
        private VisualElement tooltipFillEconomy, tooltipFillPeople;
        private Label tooltipValueEconomy, tooltipValuePeople;

        private WarSnapshot currentWarSnapshot = WarSnapshot.Inactive;
        private bool isWarTabActive = false;
        private bool wasWarActive = false;
        private bool isHoveringTechBtn = false;
        private bool isHoveringTroopsBtn = false;
        private bool surrenderArmed = false;
        private int lastButtonClickFrame = -1;
        private string _lastEnemyName;

        // Agendamentos UI Toolkit
        private readonly Dictionary<Label, IVisualElementScheduledItem> _activeTypewriters =
            new Dictionary<Label, IVisualElementScheduledItem>();
        private readonly Dictionary<Label, string> _displayedTexts =
            new Dictionary<Label, string>();
        private IVisualElementScheduledItem _statsInterpolationSchedule;

        // Cache de últimos textos definidos para evitar disparos redundantes
        private string _lastDateText;
        private string _lastSituationText;
        private string _lastLogText;

        // Valores interpolados
        private float curNature = 50f, targetNature = 50f;
        private float curEconomy = 50f, targetEconomy = 50f;
        private float curRelations = 50f, targetRelations = 50f;
        private float curPeople = 50f, targetPeople = 50f;
        private float curCorruption = 0f, targetCorruption = 0f;
        private float curWarTech = 25f, targetWarTech = 25f;
        private float curWarTroops = 25f, targetWarTroops = 25f;
        private float curWarProgress = 50f, targetWarProgress = 50f;
        private float curWarInvest = 3f, targetWarInvest = 3f;

        private bool isInitialSetupDone = false;
        private bool isInteractable = false;
        private IPanel _lastSuppressedPanel = null;

        public void SetInteractable(bool interactable)
        {
            isInteractable = interactable;
            if (!interactable)
            {
                isHoveringTechBtn = false;
                isHoveringTroopsBtn = false;
                isHoldingConvert = false;
                SetClass(btnElectionConvert, "pressed", false);
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
            }
        }

        private void Awake()
        {
            EnsureReferences();
            CacheElements();
            HideAllArrows();
        }

        private void Start()
        {
            if (dynamicLogEntry != null && enableTypewriter && gameObject.activeInHierarchy)
            {
                string initialMsg = "> [SISTEMA] Telemetria operacional. Aguardando despachos...";
                _lastLogText = SanitizeRetroText(initialMsg);
                PlayTypewriter(dynamicLogEntry, initialMsg, logTypewriterSpeed, showCursor: false);
            }
        }

        private void OnEnable()
        {
            EnsureReferences();
            CacheElements();
        }

        private void OnDisable()
        {
            StopAllTypewriters();
            StopStatsInterpolation();
        }

        private void OnDestroy()
        {
            StopAllTypewriters();
            StopStatsInterpolation();
        }

        public void EnsureReferences()
        {
            if (uiDocument == null) uiDocument = GetComponent<UIDocument>() ?? GetComponentInChildren<UIDocument>();

            if (uiDocument != null)
            {
                if (uiDocument.panelSettings == null)
                {
                    if (panelSettings != null)
                    {
                        uiDocument.panelSettings = panelSettings;
                    }
                    else
                    {
#if UNITY_EDITOR
                        var pSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PC/UI-TESTE.asset");
                        if (pSettings != null) uiDocument.panelSettings = pSettings;
#endif
                    }
                }

                if (uiDocument.visualTreeAsset == null)
                {
                    if (uxmlAsset != null)
                    {
                        uiDocument.visualTreeAsset = uxmlAsset;
                    }
                    else
                    {
#if UNITY_EDITOR
                        var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PC/RetroMonitor.uxml");
                        if (uxml != null) uiDocument.visualTreeAsset = uxml;
#endif
                    }
                }
            }

            EnsureAudioSource();

#if UNITY_EDITOR
            if (typewriterSound == null)
            {
                typewriterSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audios/menu-select-sound-100466 (mp3cut.net).mp3");
            }
#endif
        }

        private void EnsureAudioSource()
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

        private void CacheElements()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            SuppressNativeScreenPicking();

            root = uiDocument.rootVisualElement;

            // Clima / Natureza
            fillNature = root.Q<VisualElement>("fill-nature") ?? root.Q<VisualElement>("app-nature-fill");
            ghostNature = root.Q<VisualElement>("ghost-fill-nature");
            valueNature = root.Q<Label>("value-nature");
            arrowNature = root.Q<Label>("arrow-nature");
            deadOverlayNature = root.Q<VisualElement>("dead-overlay-nature");
            appNature = root.Q<VisualElement>("app-nature");

            // Economia
            fillEconomy = root.Q<VisualElement>("fill-economy") ?? root.Q<VisualElement>("app-economy-fill");
            ghostEconomy = root.Q<VisualElement>("ghost-fill-economy");
            valueEconomy = root.Q<Label>("value-economy");
            arrowEconomy = root.Q<Label>("arrow-economy");
            deadOverlayEconomy = root.Q<VisualElement>("dead-overlay-economy");
            appEconomy = root.Q<VisualElement>("app-economy");

            // Relações Internacionais
            fillRelations = root.Q<VisualElement>("fill-relations") ?? root.Q<VisualElement>("app-relations-fill");
            ghostRelations = root.Q<VisualElement>("ghost-fill-relations");
            valueRelations = root.Q<Label>("value-relations");
            arrowRelations = root.Q<Label>("arrow-relations");
            deadOverlayRelations = root.Q<VisualElement>("dead-overlay-relations");
            appRelations = root.Q<VisualElement>("app-relations");

            // População
            fillPeople = root.Q<VisualElement>("fill-people") ?? root.Q<VisualElement>("app-people-fill");
            ghostPeople = root.Q<VisualElement>("ghost-fill-people");
            valuePeople = root.Q<Label>("value-people");
            arrowPeople = root.Q<Label>("arrow-people");
            deadOverlayPeople = root.Q<VisualElement>("dead-overlay-people");
            appPeople = root.Q<VisualElement>("app-people");

            // Corrupção
            fillCorruption = root.Q<VisualElement>("fill-corruption") ?? root.Q<VisualElement>("module-corruption-fill");
            ghostCorruption = root.Q<VisualElement>("ghost-fill-corruption");
            valueCorruption = root.Q<Label>("value-corruption");
            arrowCorruption = root.Q<Label>("arrow-corruption");

            // Header & Data
            dateLabel = root.Q<Label>("date-display") ?? root.Q<Label>("monitor-date") ?? root.Q<Label>("date-label");
            situationLabel = root.Q<Label>("situation-label") ?? root.Q<Label>("situation-display");
            dynamicLogEntry = root.Q<Label>("dynamic-log-entry");

            // Tabs & Workspaces
            pcTabsContainer = root.Q<VisualElement>("pc-tabs-container");
            mainWorkspace = root.Q<VisualElement>("main-workspace");
            warWorkspace = root.Q<VisualElement>("war-workspace");
            electionWorkspace = root.Q<VisualElement>("election-workspace");

            btnTabGov = root.Q<Button>("btn-tab-gov");
            if (btnTabGov != null)
            {
                btnTabGov.userData = (Action)OnTabGovClicked;
                btnTabGov.clicked -= OnTabGovClicked;
                btnTabGov.clicked += OnTabGovClicked;
            }

            btnTabWar = root.Q<Button>("btn-tab-war");
            if (btnTabWar != null)
            {
                btnTabWar.userData = (Action)OnTabWarClicked;
                btnTabWar.clicked -= OnTabWarClicked;
                btnTabWar.clicked += OnTabWarClicked;
            }

            btnTabElection = root.Q<Button>("btn-tab-election");
            if (btnTabElection != null)
            {
                btnTabElection.userData = (Action)OnTabElectionClicked;
                btnTabElection.clicked -= OnTabElectionClicked;
                btnTabElection.clicked += OnTabElectionClicked;
            }

            // Aba CAMPANHA 2029
            electionRivalName = root.Q<Label>("election-rival-name");
            electionDebateStatus = root.Q<Label>("election-debate-status");
            electionScoreLabel = root.Q<Label>("election-score-label");
            electionScoreFill = root.Q<VisualElement>("election-score-fill");
            electionPopVal = root.Q<Label>("election-pop-val");
            electionFundsVal = root.Q<Label>("election-funds-val");
            electionDebateVal = root.Q<Label>("election-debate-val");
            electionCorrVal = root.Q<Label>("election-corr-val");
            electionConvertStatus = root.Q<Label>("election-convert-status");
            btnElectionConvert = root.Q<Button>("btn-election-convert");
            if (btnElectionConvert != null)
            {
                btnElectionConvert.userData = (Action)OnElectionConvertClicked;
                btnElectionConvert.clicked -= OnElectionConvertClicked;
                btnElectionConvert.clicked += OnElectionConvertClicked;
            }

            // Barra Geral da Guerra (Hero Panel)
            warPcPlayerName = root.Q<Label>("war-pc-player-name");
            warPcEnemyName = root.Q<Label>("war-pc-enemy-name");
            warPcPlayerPercent = root.Q<Label>("war-pc-player-percent");
            warPcEnemyPercent = root.Q<Label>("war-pc-enemy-percent");
            warPcPlayerFill = root.Q<VisualElement>("war-pc-player-fill");
            warPcEnemyFill = root.Q<VisualElement>("war-pc-enemy-fill");
            btnWarSurrenderPc = root.Q<Button>("btn-war-surrender-pc");
            if (btnWarSurrenderPc != null)
            {
                btnWarSurrenderPc.userData = (Action)OnSurrenderButtonClicked;
                btnWarSurrenderPc.clicked -= OnSurrenderButtonClicked;
                btnWarSurrenderPc.clicked += OnSurrenderButtonClicked;
            }

            // Barras de nível de Tecnologia/Tropas e barra vertical de investimentos
            CacheSegments(warTechSegments, "war-bar-tech", "war-level-seg-fill");
            CacheSegments(warTroopsSegments, "war-bar-troops", "war-level-seg-fill");
            CacheSegments(warInvestSegments, "war-invest-bar", "war-invest-seg-fill");
            arrowWarTech = root.Q<Label>("arrow-war-tech");
            arrowWarTroops = root.Q<Label>("arrow-war-troops");

            // Tooltips discretos dos botões de investir (+)
            tooltipInvestTech = root.Q<VisualElement>("tooltip-invest-tech");
            tooltipFillEconomy = root.Q<VisualElement>("tooltip-fill-economy");
            tooltipValueEconomy = root.Q<Label>("tooltip-value-economy");

            tooltipInvestTroops = root.Q<VisualElement>("tooltip-invest-troops");
            tooltipFillPeople = root.Q<VisualElement>("tooltip-fill-people");
            tooltipValuePeople = root.Q<Label>("tooltip-value-people");
            btnInvestTech = root.Q<Button>("btn-invest-tech");
            if (btnInvestTech != null)
            {
                btnInvestTech.userData = (Action)OnInvestTechClicked;
                btnInvestTech.clicked -= OnInvestTechClicked;
                btnInvestTech.clicked += OnInvestTechClicked;
                btnInvestTech.RegisterCallback<PointerEnterEvent>(_ => isHoveringTechBtn = true);
                btnInvestTech.RegisterCallback<MouseOverEvent>(_ => isHoveringTechBtn = true);
                btnInvestTech.RegisterCallback<PointerLeaveEvent>(_ => isHoveringTechBtn = false);
                btnInvestTech.RegisterCallback<MouseOutEvent>(_ => isHoveringTechBtn = false);
            }

            btnInvestTroops = root.Q<Button>("btn-invest-troops");
            if (btnInvestTroops != null)
            {
                btnInvestTroops.userData = (Action)OnInvestTroopsClicked;
                btnInvestTroops.clicked -= OnInvestTroopsClicked;
                btnInvestTroops.clicked += OnInvestTroopsClicked;
                btnInvestTroops.RegisterCallback<PointerEnterEvent>(_ => isHoveringTroopsBtn = true);
                btnInvestTroops.RegisterCallback<MouseOverEvent>(_ => isHoveringTroopsBtn = true);
                btnInvestTroops.RegisterCallback<PointerLeaveEvent>(_ => isHoveringTroopsBtn = false);
                btnInvestTroops.RegisterCallback<MouseOutEvent>(_ => isHoveringTroopsBtn = false);
            }
        }

        /// <summary>Preenche a lista com os elementos de preenchimento (na ordem do documento) dentro do container.</summary>
        private void CacheSegments(List<VisualElement> list, string containerName, string fillClass)
        {
            list.Clear();
            var container = root.Q<VisualElement>(containerName);
            if (container == null) return;

            foreach (var fill in container.Query<VisualElement>(className: fillClass).ToList())
            {
                list.Add(fill);
            }
        }
        private Coroutine fadeRoutineNature;
        private Coroutine fadeRoutineEconomy;
        private Coroutine fadeRoutineRelations;
        private Coroutine fadeRoutinePeople;
        private Coroutine fadeRoutineCorruption;
        private Coroutine fadeRoutineWarTech;
        private Coroutine fadeRoutineWarTroops;

        private void OnTabGovClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            PlayTypewriterSound();
            SetActiveTab(MonitorTab.Government);
        }

        private void OnTabWarClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            if (currentWarSnapshot == null || !currentWarSnapshot.IsActive) return;
            PlayTypewriterSound();
            SetActiveTab(MonitorTab.War);
        }

        private void OnTabElectionClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            if (currentElectionSnapshot == null || !currentElectionSnapshot.IsActive) return;
            PlayTypewriterSound();
            SetActiveTab(MonitorTab.Election);
        }

        public void SetWarTabActive(bool warTab)
        {
            SetActiveTab(warTab ? MonitorTab.War : MonitorTab.Government);
        }

        public void SetElectionTabActive(bool electionTab)
        {
            SetActiveTab(electionTab ? MonitorTab.Election : MonitorTab.Government);
        }

        private void SetActiveTab(MonitorTab target)
        {
            bool warAvailable = currentWarSnapshot != null && currentWarSnapshot.IsActive;
            bool electionAvailable = currentElectionSnapshot != null && currentElectionSnapshot.IsActive;

            if (target == MonitorTab.War && !warAvailable) target = MonitorTab.Government;
            if (target == MonitorTab.Election && !electionAvailable) target = MonitorTab.Government;

            activeTab = target;
            isWarTabActive = activeTab == MonitorTab.War;

            SetElementVisible(mainWorkspace, activeTab == MonitorTab.Government);
            SetElementVisible(warWorkspace, activeTab == MonitorTab.War);
            SetElementVisible(electionWorkspace, activeTab == MonitorTab.Election);

            SetClass(btnTabGov, "active-tab", activeTab == MonitorTab.Government);
            SetClass(btnTabWar, "active-tab", activeTab == MonitorTab.War);
            SetClass(btnTabElection, "active-tab", activeTab == MonitorTab.Election);

            if (!isWarTabActive)
            {
                isHoveringTechBtn = false;
                isHoveringTroopsBtn = false;
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
            }

            if (activeTab != MonitorTab.Election)
            {
                isHoldingConvert = false;
                SetClass(btnElectionConvert, "pressed", false);
            }
        }

        private void OnElectionConvertClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            TriggerCampaignConversion();
        }

        private void TriggerCampaignConversion()
        {
            if (currentElectionSnapshot == null || !currentElectionSnapshot.IsActive) return;

            PlayTypewriterSound();

            if (!currentElectionSnapshot.CanConvert)
            {
                string reason = !string.IsNullOrEmpty(currentElectionSnapshot.ConvertBlockReason)
                    ? currentElectionSnapshot.ConvertBlockReason
                    : "Conversao indisponivel no momento.";
                LogMessage($"> [ELEICAO 2029] {SanitizeRetroText(reason)}", "log-warning");
                return;
            }

            OnCampaignConversionRequested?.Invoke();
        }

        private void OnInvestTechClicked() => HandleInvestClick(WarAttribute.Technology);

        private void OnInvestTroopsClicked() => HandleInvestClick(WarAttribute.Troops);

        private void HandleInvestClick(WarAttribute attribute)
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            if (currentWarSnapshot == null || !currentWarSnapshot.IsActive) return;

            PlayTypewriterSound();

            bool tech = attribute == WarAttribute.Technology;
            bool canInvest = tech ? currentWarSnapshot.CanInvestTechnology : currentWarSnapshot.CanInvestTroops;
            if (!canInvest)
            {
                string reason;
                if (currentWarSnapshot.RemainingInvestmentClicks <= 0)
                    reason = $"> [ORCAMENTO MILITAR] Limite mensal de {currentWarSnapshot.MaxInvestmentClicks} investimentos atingido.";
                else if ((tech ? currentWarSnapshot.Technology : currentWarSnapshot.Troops) >= StatBlock.MaxValue)
                    reason = tech ? "> [ORCAMENTO MILITAR] Tecnologia ja esta no nivel maximo." : "> [ORCAMENTO MILITAR] Tropas ja estao no nivel maximo.";
                else
                    reason = tech ? "> [ORCAMENTO MILITAR] Economia no piso de seguranca." : "> [ORCAMENTO MILITAR] Populacao no piso de seguranca.";
                LogMessage(reason, "log-warning");
                return;
            }

            OnWarInvestmentRequested?.Invoke(attribute);
        }
        private void OnSurrenderButtonClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;
            if (currentWarSnapshot == null || !currentWarSnapshot.IsActive || !currentWarSnapshot.CanSurrender) return;

            PlayTypewriterSound();
            if (!surrenderArmed)
            {
                surrenderArmed = true;
                if (btnWarSurrenderPc != null) btnWarSurrenderPc.text = "CONFIRMAR?";
                LogMessage("> [ALERTA] Clique novamente em CONFIRMAR? para aceitar rendicao incondicional.", "log-alert");
                return;
            }

            surrenderArmed = false;
            if (btnWarSurrenderPc != null) btnWarSurrenderPc.text = "RENDER-SE";
            OnWarSurrenderRequested?.Invoke();
        }

        private static void SetElementVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            if (visible)
            {
                el.RemoveFromClassList("hidden");
                el.style.display = DisplayStyle.Flex;
                el.style.visibility = Visibility.Visible;
                el.style.opacity = 1f;
            }
            else
            {
                el.AddToClassList("hidden");
                el.style.display = DisplayStyle.None;
            }
        }

        public void RenderWar(WarSnapshot war)
        {
            currentWarSnapshot = war ?? WarSnapshot.Inactive;
            bool active = currentWarSnapshot.IsActive;

            UpdateTabsStripVisibility();

            if (active && !wasWarActive)
            {
                wasWarActive = true;
                _lastEnemyName = null;
                curWarTech = targetWarTech = currentWarSnapshot.Technology;
                curWarTroops = targetWarTroops = currentWarSnapshot.Troops;
                curWarProgress = targetWarProgress = currentWarSnapshot.Progress;
                curWarInvest = targetWarInvest = currentWarSnapshot.RemainingInvestmentClicks;
                SetActiveTab(MonitorTab.War);
                UpdateSituation("EM GUERRA");
                LogMessage("> [ALERTA MILITAR] Conflito armado iniciado! Aba GUERRA liberada no topo.", "log-alert");
            }
            else if (!active && wasWarActive)
            {
                wasWarActive = false;
                surrenderArmed = false;
                _lastEnemyName = null;
                if (activeTab == MonitorTab.War)
                    SetActiveTab(MonitorTab.Government);
                UpdateSituation(currentElectionSnapshot.IsActive ? "ELEICAO 2029" : "ESTAVEL");
            }
            else if (!active && activeTab == MonitorTab.War)
            {
                SetActiveTab(MonitorTab.Government);
            }

            if (!active) return;

            UpdateWarNames();

            if (btnWarSurrenderPc != null)
            {
                SetElementVisible(btnWarSurrenderPc, currentWarSnapshot.CanSurrender);
                if (!currentWarSnapshot.CanSurrender)
                {
                    surrenderArmed = false;
                    btnWarSurrenderPc.text = "RENDER-SE";
                }
            }

            UpdateWarTabElements();
        }

        public void RenderElection(ElectionSnapshot election, StatBlock stats, string rivalDisplayName = null)
        {
            currentElectionSnapshot = election ?? ElectionSnapshot.Inactive;
            bool active = currentElectionSnapshot.IsActive;

            UpdateTabsStripVisibility();

            if (active && !wasElectionActive)
            {
                wasElectionActive = true;
                wasConversionUnlocked = currentElectionSnapshot.IsConversionUnlocked;
                if (!wasWarActive)
                {
                    SetActiveTab(MonitorTab.Election);
                    UpdateSituation("ELEICAO 2029");
                }
                LogMessage("> [ELEICAO 2029] Campanha eleitoral iniciada! Aba CAMPANHA 2029 liberada.", "log-system");
            }
            else if (!active && wasElectionActive)
            {
                wasElectionActive = false;
                wasConversionUnlocked = false;
                if (activeTab == MonitorTab.Election)
                    SetActiveTab(MonitorTab.Government);
            }
            else if (!active && activeTab == MonitorTab.Election)
            {
                SetActiveTab(MonitorTab.Government);
            }

            if (!active) return;

            if (currentElectionSnapshot.IsConversionUnlocked && !wasConversionUnlocked)
            {
                wasConversionUnlocked = true;
                LogMessage("> [ELEICAO 2029] Conversao de Fundo de Campanha liberada na aba CAMPANHA 2029.", "log-positive");
            }

            if (electionRivalName != null)
            {
                string display = !string.IsNullOrEmpty(rivalDisplayName)
                    ? rivalDisplayName
                    : (!string.IsNullOrEmpty(currentElectionSnapshot.RivalDisplayName)
                        ? currentElectionSnapshot.RivalDisplayName
                        : "OPOSICAO");
                electionRivalName.text = SanitizeRetroText(display).ToUpperInvariant();
            }

            if (electionDebateStatus != null)
            {
                if (currentElectionSnapshot.IsDebateDone)
                {
                    int totalMd3 = currentElectionSnapshot.DebateMd3Results != null && currentElectionSnapshot.DebateMd3Results.Length > 0
                        ? currentElectionSnapshot.DebateMd3Results.Length
                        : 5;
                    electionDebateStatus.text = $"DEBATE: {currentElectionSnapshot.DebateMd3Wins}/{totalMd3} MD3";
                }
                else
                {
                    int m = currentElectionSnapshot.MonthsUntilDebate;
                    electionDebateStatus.text = m == 0 ? "DEBATE NESTE MES!" : $"DEBATE EM {m} MES(ES)";
                }
            }

            if (electionScoreLabel != null)
            {
                electionScoreLabel.text = $"{currentElectionSnapshot.VisibleScore} / {currentElectionSnapshot.Threshold}";
            }

            if (electionScoreFill != null)
            {
                float ratio = currentElectionSnapshot.Threshold > 0
                    ? Mathf.Clamp01((float)currentElectionSnapshot.VisibleScore / currentElectionSnapshot.Threshold)
                    : 0f;
                electionScoreFill.style.width = new Length(ratio * 100f, LengthUnit.Percent);
                SetClass(electionScoreFill, "score-winning", currentElectionSnapshot.VisibleScore > currentElectionSnapshot.Threshold);
            }

            if (electionPopVal != null)
                electionPopVal.text = $"POP: {(stats != null ? stats.popularApproval : 0)}";
            if (electionFundsVal != null)
                electionFundsVal.text = $"FUNDOS: {currentElectionSnapshot.CampaignFunds}";
            if (electionDebateVal != null)
                electionDebateVal.text = "DEBATE: ??";
            if (electionCorrVal != null)
                electionCorrVal.text = $"CORR: -{(stats != null ? stats.corruption : 0)}";

            if (btnElectionConvert != null)
            {
                btnElectionConvert.text =
                    $"CONVERTER (-{currentElectionSnapshot.EconomyCostPerConversion}% ECO -> +{currentElectionSnapshot.FundsPerConversion} FUNDOS / +{currentElectionSnapshot.CorruptionPerConversion}% CORR)";
                SetClass(btnElectionConvert, "btn-disabled", !currentElectionSnapshot.CanConvert);
            }

            if (electionConvertStatus != null)
            {
                if (currentElectionSnapshot.CanConvert)
                {
                    electionConvertStatus.text = "PRONTO PARA CONVERSAO";
                    SetClass(electionConvertStatus, "status-blocked", false);
                }
                else
                {
                    electionConvertStatus.text = SanitizeRetroText(currentElectionSnapshot.ConvertBlockReason).ToUpperInvariant();
                    SetClass(electionConvertStatus, "status-blocked", true);
                }
            }
        }

        private void UpdateTabsStripVisibility()
        {
            bool warActive = currentWarSnapshot != null && currentWarSnapshot.IsActive;
            bool electionActive = currentElectionSnapshot != null && currentElectionSnapshot.IsActive;
            bool anyExtraTab = warActive || electionActive;

            SetElementVisible(pcTabsContainer, anyExtraTab);
            SetElementVisible(btnTabWar, warActive);
            SetElementVisible(btnTabElection, electionActive);

            if (situationLabel?.parent != null)
            {
                SetElementVisible(situationLabel.parent, !anyExtraTab);
            }
        }

        /// <summary>Nomes dos dois lados da guerra: digitados (typewriter) quando a guerra começa ou o alvo muda.</summary>
        private void UpdateWarNames()
        {
            string enemy = string.IsNullOrEmpty(currentWarSnapshot.TargetId)
                ? DefaultEnemyName
                : SanitizeRetroText(currentWarSnapshot.TargetId).ToUpperInvariant();

            if (string.Equals(_lastEnemyName, enemy, StringComparison.Ordinal)) return;
            _lastEnemyName = enemy;

            PlayTypewriter(warPcPlayerName, PlayerCountryName, logTypewriterSpeed, showCursor: false);
            PlayTypewriter(warPcEnemyName, enemy, logTypewriterSpeed, showCursor: false);
        }

        private void UpdateWarTabElements()
        {
            if (currentWarSnapshot == null || !currentWarSnapshot.IsActive)
            {
                if (btnWarSurrenderPc != null) SetElementVisible(btnWarSurrenderPc, false);
                return;
            }

            SetClass(btnInvestTech, "btn-disabled", !currentWarSnapshot.CanInvestTechnology);
            SetClass(btnInvestTroops, "btn-disabled", !currentWarSnapshot.CanInvestTroops);
        }

        private static void SetClass(VisualElement el, string className, bool enabled)
        {
            if (el == null) return;
            if (enabled) el.AddToClassList(className);
            else el.RemoveFromClassList(className);
        }
        public void UpdateSnapshot(RunSnapshot snapshot, ResolutionReport lastReport = null)
        {
            if (snapshot == null) return;

            EnsureReferences();
            CacheElements();

            float prevNature = targetNature;
            float prevEconomy = targetEconomy;
            float prevRelations = targetRelations;
            float prevPeople = targetPeople;
            float prevCorruption = targetCorruption;
            float prevWarTech = targetWarTech;
            float prevWarTroops = targetWarTroops;
            float prevWarProgress = targetWarProgress;

            targetNature = snapshot.Stats.climaticChanges;
            targetEconomy = snapshot.Stats.economy;
            targetRelations = snapshot.Stats.internationalRelations;
            targetPeople = snapshot.Stats.popularApproval;
            targetCorruption = snapshot.Stats.corruption;

            bool wasActiveBeforeRender = wasWarActive;
            RenderWar(snapshot.War);
            RenderElection(snapshot.Election, snapshot.Stats);
            if (snapshot.War != null && snapshot.War.IsActive)
            {
                targetWarTech = snapshot.War.Technology;
                targetWarTroops = snapshot.War.Troops;
                targetWarProgress = snapshot.War.Progress;
                targetWarInvest = snapshot.War.RemainingInvestmentClicks;
                if (!wasActiveBeforeRender)
                {
                    prevWarTech = targetWarTech;
                    prevWarTroops = targetWarTroops;
                    prevWarProgress = targetWarProgress;
                }
            }

            UpdateDateDisplay(snapshot.DisplayDate);

            if (!isInitialSetupDone)
            {
                // Primeira inicialização: valores imediatos
                curNature = targetNature;
                curEconomy = targetEconomy;
                curRelations = targetRelations;
                curPeople = targetPeople;
                curCorruption = targetCorruption;
                curWarTech = targetWarTech;
                curWarTroops = targetWarTroops;
                curWarProgress = targetWarProgress;
                curWarInvest = targetWarInvest;
                ApplyVisualValues();
                isInitialSetupDone = true;
                return;
            }

            // Variação de Atributos com Feedback Visual
            float dNature = targetNature - prevNature;
            float dEconomy = targetEconomy - prevEconomy;
            float dRelations = targetRelations - prevRelations;
            float dPeople = targetPeople - prevPeople;
            float dCorruption = targetCorruption - prevCorruption;
            float dWarTech = targetWarTech - prevWarTech;
            float dWarTroops = targetWarTroops - prevWarTroops;
            float dWarProgress = targetWarProgress - prevWarProgress;

            if (lastReport != null && lastReport.impactsApplied != null)
            {
                dNature = lastReport.impactsApplied.climaticChanges;
                dEconomy = lastReport.impactsApplied.economy;
                dRelations = lastReport.impactsApplied.internationalRelations;
                dPeople = lastReport.impactsApplied.popularApproval;
                dCorruption = lastReport.impactsApplied.corruption;
            }

            // Exibe setas ▲ / ▼ apenas se houver variação real
            if (Mathf.Abs(dNature) >= 0.1f) ShowArrow(arrowNature, dNature, isCorruption: false, isPreview: false, ref fadeRoutineNature);
            if (Mathf.Abs(dEconomy) >= 0.1f) ShowArrow(arrowEconomy, dEconomy, isCorruption: false, isPreview: false, ref fadeRoutineEconomy);
            if (Mathf.Abs(dRelations) >= 0.1f) ShowArrow(arrowRelations, dRelations, isCorruption: false, isPreview: false, ref fadeRoutineRelations);
            if (Mathf.Abs(dPeople) >= 0.1f) ShowArrow(arrowPeople, dPeople, isCorruption: false, isPreview: false, ref fadeRoutinePeople);
            if (Mathf.Abs(dCorruption) >= 0.1f) ShowArrow(arrowCorruption, dCorruption, isCorruption: true, isPreview: false, ref fadeRoutineCorruption);
            if (Mathf.Abs(dWarTech) >= 0.1f) ShowArrow(arrowWarTech, dWarTech, isCorruption: false, isPreview: false, ref fadeRoutineWarTech);
            if (Mathf.Abs(dWarTroops) >= 0.1f) ShowArrow(arrowWarTroops, dWarTroops, isCorruption: false, isPreview: false, ref fadeRoutineWarTroops);

            // Ghost fills
            if (Mathf.Abs(dNature) >= 0.1f) TriggerGhost(ghostNature, prevNature, targetNature);
            if (Mathf.Abs(dEconomy) >= 0.1f) TriggerGhost(ghostEconomy, prevEconomy, targetEconomy);
            if (Mathf.Abs(dRelations) >= 0.1f) TriggerGhost(ghostRelations, prevRelations, targetRelations);
            if (Mathf.Abs(dPeople) >= 0.1f) TriggerGhost(ghostPeople, prevPeople, targetPeople);
            if (Mathf.Abs(dCorruption) >= 0.1f) TriggerGhost(ghostCorruption, prevCorruption, targetCorruption);

            bool hasChange = Mathf.Abs(dNature) > 0.1f || Mathf.Abs(dEconomy) > 0.1f ||
                             Mathf.Abs(dRelations) > 0.1f || Mathf.Abs(dPeople) > 0.1f ||
                             Mathf.Abs(dCorruption) > 0.1f || Mathf.Abs(dWarTech) > 0.1f ||
                             Mathf.Abs(dWarTroops) > 0.1f || Mathf.Abs(dWarProgress) > 0.1f;

            // Dispara animação de interpolação sincronizada de preenchimento e números
            AnimateStatsInterpolation(targetNature, targetEconomy, targetRelations, targetPeople, targetCorruption, statsInterpolationDuration);

            if (hasChange && triggerGlitchOnChanges)
            {
                TriggerGlitch();
            }
        }


        public void ShowPreviewImpacts(StatBlock impacts)
        {
            if (impacts == null)
            {
                ClearPreviewImpacts();
                return;
            }

            EnsureReferences();
            CacheElements();

            ShowArrow(arrowNature, impacts.climaticChanges, isCorruption: false, isPreview: true, ref fadeRoutineNature);
            ShowArrow(arrowEconomy, impacts.economy, isCorruption: false, isPreview: true, ref fadeRoutineEconomy);
            ShowArrow(arrowRelations, impacts.internationalRelations, isCorruption: false, isPreview: true, ref fadeRoutineRelations);
            ShowArrow(arrowPeople, impacts.popularApproval, isCorruption: false, isPreview: true, ref fadeRoutinePeople);
            ShowArrow(arrowCorruption, impacts.corruption, isCorruption: true, isPreview: true, ref fadeRoutineCorruption);
        }

        public void ClearPreviewImpacts()
        {
            EnsureReferences();
            CacheElements();

            HideArrowImmediate(arrowNature, ref fadeRoutineNature);
            HideArrowImmediate(arrowEconomy, ref fadeRoutineEconomy);
            HideArrowImmediate(arrowRelations, ref fadeRoutineRelations);
            HideArrowImmediate(arrowPeople, ref fadeRoutinePeople);
            HideArrowImmediate(arrowCorruption, ref fadeRoutineCorruption);
        }

        private void TriggerGhost(VisualElement ghostEl, float fromVal, float toVal)
        {
            if (ghostEl == null) return;
            float height = Mathf.Max(fromVal, toVal);
            ghostEl.style.height = Length.Percent(Mathf.Clamp(height, 0f, 100f));
            ghostEl.style.opacity = 0.8f;
            ghostEl.style.display = DisplayStyle.Flex;

            if (gameObject.activeInHierarchy && isActiveAndEnabled)
            {
                StartCoroutine(FadeOutGhostRoutine(ghostEl));
            }
        }

        private IEnumerator FadeOutGhostRoutine(VisualElement ghostEl)
        {
            yield return new WaitForSeconds(1.0f);
            if (ghostEl == null) yield break;

            float opacity = 0.8f;
            while (opacity > 0.05f)
            {
                opacity -= Time.deltaTime * 2.0f;
                ghostEl.style.opacity = opacity;
                yield return null;
            }
            ghostEl.style.display = DisplayStyle.None;
        }

        public void UpdateDateDisplay(string displayDate)
        {
            if (dateLabel == null || string.IsNullOrEmpty(displayDate)) return;

            string fullText = $"DATA: {displayDate}";
            string sanitized = SanitizeRetroText(fullText);

            if (string.Equals(_lastDateText, sanitized, StringComparison.Ordinal) && dateLabel.text == sanitized)
            {
                return;
            }

            _lastDateText = sanitized;

            if (enableTypewriter && gameObject.activeInHierarchy && isActiveAndEnabled && dateLabel.panel != null)
            {
                PlayTypewriter(dateLabel, sanitized, dateTypewriterSpeed, showCursor: false);
            }
            else
            {
                dateLabel.text = sanitized;
            }
        }

        public void UpdateSituation(string situationText)
        {
            if (situationLabel == null || string.IsNullOrEmpty(situationText)) return;

            string formatted = situationText.StartsWith("SITUAÇÃO:", StringComparison.OrdinalIgnoreCase)
                ? situationText
                : $"SITUAÇÃO: {situationText}";
            string sanitized = SanitizeRetroText(formatted);

            if (string.Equals(_lastSituationText, sanitized, StringComparison.Ordinal) && situationLabel.text == sanitized)
            {
                return;
            }

            _lastSituationText = sanitized;

            if (enableTypewriter && gameObject.activeInHierarchy && isActiveAndEnabled && situationLabel.panel != null)
            {
                PlayTypewriter(situationLabel, sanitized, situationTypewriterSpeed, showCursor: false);
            }
            else
            {
                situationLabel.text = sanitized;
            }
        }

        public void NotifyNewProposal(CardDefinition card)
        {
            if (card == null) return;

            string title = !string.IsNullOrEmpty(card.categoryTag) ? card.categoryTag : card.title;
            string message = $"> [DESPACHO] Nova proposta: \"{title}\"";
            string sanitized = SanitizeRetroText(message);

            if (dynamicLogEntry != null)
            {
                SetLogVariantClass("log-dispatch");

                if (!string.Equals(_lastLogText, sanitized, StringComparison.Ordinal) || dynamicLogEntry.text != sanitized)
                {
                    _lastLogText = sanitized;
                    if (enableTypewriter && gameObject.activeInHierarchy && isActiveAndEnabled && dynamicLogEntry.panel != null)
                    {
                        PlayTypewriter(dynamicLogEntry, sanitized, logTypewriterSpeed, showCursor: true);
                    }
                    else
                    {
                        dynamicLogEntry.text = sanitized;
                    }
                }
            }

            if (triggerGlitchOnChanges)
            {
                TriggerGlitch(0.3f);
            }
        }

        public void NotifyTermination(RunTermination termination)
        {
            if (termination.IsOngoing) return;

            string reason = !string.IsNullOrEmpty(termination.reason) ? termination.reason : (termination.IsVictory ? "Mandato cumprido com êxito!" : "Mandato encerrado prematuramente.");
            string message = $"> [FIM DE JOGO] {reason}";
            string sanitized = SanitizeRetroText(message);

            if (dynamicLogEntry != null)
            {
                SetLogVariantClass(termination.IsVictory ? "log-system" : "log-alert");

                if (!string.Equals(_lastLogText, sanitized, StringComparison.Ordinal) || dynamicLogEntry.text != sanitized)
                {
                    _lastLogText = sanitized;
                    if (enableTypewriter && gameObject.activeInHierarchy && isActiveAndEnabled && dynamicLogEntry.panel != null)
                    {
                        PlayTypewriter(dynamicLogEntry, sanitized, logTypewriterSpeed, showCursor: true);
                    }
                    else
                    {
                        dynamicLogEntry.text = sanitized;
                    }
                }
            }

            TriggerGlitch(0.8f);
        }

        private void Update()
        {
            SuppressNativeScreenPicking();

            // Fallback para edição/visualização no editor quando não estiver executando
            if (_statsInterpolationSchedule == null && !Application.isPlaying)
            {
                ApplyVisualValues();
            }

            if (Application.isPlaying && isWarTabActive && isInteractable)
            {
                bool showTech = btnInvestTech != null && (isHoveringTechBtn || btnInvestTech.ClassListContains("hovered"));
                bool showTroops = btnInvestTroops != null && (isHoveringTroopsBtn || btnInvestTroops.ClassListContains("hovered"));
                SetElementVisible(tooltipInvestTech, showTech);
                SetElementVisible(tooltipInvestTroops, showTroops);
            }
            else if (Application.isPlaying)
            {
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
            }

            // Segurar-para-repetir no botão de conversão da aba CAMPANHA 2029 (somente no contexto PcTerminal)
            if (Application.isPlaying && activeTab == MonitorTab.Election && isInteractable &&
                btnElectionConvert != null && btnElectionConvert.ClassListContains("hovered") &&
                Input.GetMouseButton(0) && currentElectionSnapshot != null && currentElectionSnapshot.CanConvert)
            {
                SetClass(btnElectionConvert, "pressed", true);
                if (!isHoldingConvert)
                {
                    isHoldingConvert = true;
                    convertHoldTimer = 0f;
                    convertRepeatTimer = 0f;
                }
                else
                {
                    convertHoldTimer += Time.unscaledDeltaTime;
                    if (convertHoldTimer >= ConvertHoldDelay)
                    {
                        convertRepeatTimer += Time.unscaledDeltaTime;
                        if (convertRepeatTimer >= ConvertRepeatInterval)
                        {
                            convertRepeatTimer = 0f;
                            TriggerCampaignConversion();
                        }
                    }
                }
            }
            else
            {
                if (isHoldingConvert)
                {
                    isHoldingConvert = false;
                    SetClass(btnElectionConvert, "pressed", false);
                }
            }
        }

        private void SuppressNativeScreenPicking()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            var panel = uiDocument.rootVisualElement.panel;
            if (panel == null || _lastSuppressedPanel == panel) return;

            try
            {
                var prop = panel.GetType().GetProperty("screenToPanelSpace",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (prop != null && prop.CanWrite)
                {
                    Func<Vector2, Vector3> offscreen = _ => new Vector3(-99999f, -99999f, 0f);
                    prop.SetValue(panel, offscreen);
                    _lastSuppressedPanel = panel;
                }
            }
            catch
            {
                // Ignorado se a propriedade não estiver acessível
            }
        }

        private void ApplyVisualValues()
        {
            ApplyBar(fillNature, valueNature, deadOverlayNature, curNature);
            ApplyBar(fillEconomy, valueEconomy, deadOverlayEconomy, curEconomy);
            ApplyBar(fillRelations, valueRelations, deadOverlayRelations, curRelations);
            ApplyBar(fillPeople, valuePeople, deadOverlayPeople, curPeople);
            ApplyBar(fillCorruption, valueCorruption, null, curCorruption);

            ApplyWarProgress(curWarProgress);
            ApplyLevelBar(warTechSegments, curWarTech);
            ApplyLevelBar(warTroopsSegments, curWarTroops);
            ApplyInvestBar(curWarInvest);

            ApplyHorizontalBar(tooltipFillEconomy, tooltipValueEconomy, curEconomy);
            ApplyHorizontalBar(tooltipFillPeople, tooltipValuePeople, curPeople);
        }

        /// <summary>Barra geral da guerra (verde x vermelho) e as duas porcentagens, interpoladas juntas.</summary>
        private void ApplyWarProgress(float progress)
        {
            float clamped = Mathf.Clamp(progress, 0f, 100f);
            int shown = Mathf.RoundToInt(clamped);

            if (warPcPlayerFill != null) warPcPlayerFill.style.width = Length.Percent(clamped);
            if (warPcEnemyFill != null) warPcEnemyFill.style.width = Length.Percent(100f - clamped);
            if (warPcPlayerPercent != null) warPcPlayerPercent.text = $"{shown}%";
            if (warPcEnemyPercent != null) warPcEnemyPercent.text = $"{100 - shown}%";
        }

        /// <summary>Barra de 4 níveis: cada segmento enche conforme o valor (25 pontos por nível), com preenchimento parcial durante a interpolação.</summary>
        private static void ApplyLevelBar(List<VisualElement> segmentFills, float points)
        {
            for (int i = 0; i < segmentFills.Count; i++)
            {
                float fill = Mathf.Clamp01((points - i * WarSnapshot.LevelStep) / WarSnapshot.LevelStep);
                segmentFills[i].style.width = Length.Percent(fill * 100f);
            }
        }

        /// <summary>Barra vertical de investimentos disponíveis: 1 segmento por clique restante (o primeiro é o de baixo).</summary>
        private void ApplyInvestBar(float remainingClicks)
        {
            for (int i = 0; i < warInvestSegments.Count; i++)
            {
                float fill = Mathf.Clamp01(remainingClicks - i);
                warInvestSegments[i].style.height = Length.Percent(fill * 100f);
            }
        }

        private static void ApplyHorizontalBar(VisualElement fill, Label label, float val)
        {
            if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp(val, 0f, 100f));
            if (label != null) label.text = $"{Mathf.RoundToInt(val)}%";
        }

        private void ApplyBar(VisualElement fill, Label label, VisualElement deadOverlay, float val)
        {
            if (fill != null)
            {
                fill.style.height = Length.Percent(Mathf.Clamp(val, 0f, 100f));
            }

            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(val)}%";
            }

            if (deadOverlay != null)
            {
                deadOverlay.style.display = val <= 0.5f ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void HideAllArrows()
        {
            HideArrowImmediate(arrowNature);
            HideArrowImmediate(arrowEconomy);
            HideArrowImmediate(arrowRelations);
            HideArrowImmediate(arrowPeople);
            HideArrowImmediate(arrowCorruption);
            HideArrowImmediate(arrowWarTech);
            HideArrowImmediate(arrowWarTroops);
        }

        private void ShowArrow(Label arrow, float delta, bool isCorruption, bool isPreview, ref Coroutine fadeRoutine)
        {
            if (arrow == null) return;

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            if (Mathf.Abs(delta) < 0.1f)
            {
                HideArrowImmediate(arrow, ref fadeRoutine);
                return;
            }

            bool isPositive = delta > 0;

            arrow.RemoveFromClassList("arrow-up");
            arrow.RemoveFromClassList("arrow-down");
            arrow.RemoveFromClassList("arrow-up-bad");
            arrow.RemoveFromClassList("arrow-down-good");

            if (isCorruption)
            {
                arrow.AddToClassList(isPositive ? "arrow-up-bad" : "arrow-down-good");
            }
            else
            {
                arrow.AddToClassList(isPositive ? "arrow-up" : "arrow-down");
            }

            arrow.text = string.Empty;
            arrow.style.borderTopColor = StyleKeyword.Null;
            arrow.style.borderRightColor = StyleKeyword.Null;
            arrow.style.borderBottomColor = StyleKeyword.Null;
            arrow.style.borderLeftColor = StyleKeyword.Null;
            arrow.style.color = StyleKeyword.Null;
            arrow.style.opacity = 1f;

            if (!isPreview && gameObject.activeInHierarchy && isActiveAndEnabled)
            {
                fadeRoutine = StartCoroutine(FadeOutArrowRoutine(arrow, arrowDuration));
            }
        }

        private IEnumerator FadeOutArrowRoutine(Label arrow, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (arrow == null) yield break;

            float opacity = 1f;
            while (opacity > 0.05f)
            {
                opacity -= Time.deltaTime * 3f;
                arrow.style.opacity = opacity;
                yield return null;
            }

            HideArrowImmediate(arrow);
        }

        private void HideArrowImmediate(Label arrow)
        {
            if (arrow == null) return;
            arrow.text = string.Empty;
            arrow.style.opacity = 0f;
            arrow.RemoveFromClassList("arrow-up");
            arrow.RemoveFromClassList("arrow-down");
            arrow.RemoveFromClassList("arrow-up-bad");
            arrow.RemoveFromClassList("arrow-down-good");
        }

        private void HideArrowImmediate(Label arrow, ref Coroutine fadeRoutine)
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }
            HideArrowImmediate(arrow);
        }

        public void TriggerGlitch(float strength = 0.4f)
        {
            if (crtMaterial != null && crtMaterial.HasProperty("_GlitchStrength") && gameObject.activeInHierarchy && isActiveAndEnabled)
            {
                StartCoroutine(GlitchPulseRoutine(strength));
            }
        }

        private IEnumerator GlitchPulseRoutine(float strength)
        {
            crtMaterial.SetFloat("_GlitchStrength", strength);
            yield return new WaitForSeconds(0.15f);
            crtMaterial.SetFloat("_GlitchStrength", 0.0f);
        }

        // =========================================================================
        // TYPEWRITER & FORMATAÇÃO RETRÔ
        private float _lastTypewriterSoundTime = -1f;

        public void PlayTypewriterSound()
        {
            if (typewriterSound == null) return;
            if (Time.unscaledTime - _lastTypewriterSoundTime < minTypewriterSoundInterval) return;
            _lastTypewriterSoundTime = Time.unscaledTime;

            EnsureAudioSource();
            if (audioSource == null) return;

            float originalPitch = audioSource.pitch;
            audioSource.pitch = UnityEngine.Random.Range(typewriterPitchVariation.x, typewriterPitchVariation.y);
            audioSource.PlayOneShot(typewriterSound, typewriterSoundVolume);
            audioSource.pitch = originalPitch;
        }

        public void PlayTypewriter(Label label, string fullText, float charsPerSecond = 45f, bool showCursor = true, Action onComplete = null)
        {
            if (label == null) return;

            fullText = SanitizeRetroText(fullText);

            // Se o texto já está completamente exibido e idêntico, e não há animação rodando, não reinicia
            if (_displayedTexts.TryGetValue(label, out var lastText) && string.Equals(lastText, fullText, StringComparison.Ordinal))
            {
                if (!_activeTypewriters.ContainsKey(label))
                {
                    label.text = fullText;
                    onComplete?.Invoke();
                    return;
                }
            }

            if (_activeTypewriters.TryGetValue(label, out var prevSchedule) && prevSchedule != null)
            {
                prevSchedule.Pause();
                _activeTypewriters.Remove(label);
            }

            _displayedTexts[label] = fullText;

            if (string.IsNullOrEmpty(fullText))
            {
                label.text = string.Empty;
                onComplete?.Invoke();
                return;
            }

            if (!enableTypewriter || charsPerSecond <= 0f || label.panel == null)
            {
                label.text = fullText;
                onComplete?.Invoke();
                return;
            }

            label.text = showCursor ? "█" : string.Empty;

            float startTime = Time.unscaledTime;
            int totalChars = fullText.Length;
            float duration = totalChars / Mathf.Max(1f, charsPerSecond);
            int lastLength = 0;

            var schedule = label.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - startTime;
                int currentLength = Mathf.Clamp(Mathf.RoundToInt((elapsed / Mathf.Max(0.01f, duration)) * totalChars), 0, totalChars);

                if (currentLength > lastLength)
                {
                    for (int i = lastLength; i < currentLength; i++)
                    {
                        if (!char.IsWhiteSpace(fullText[i]))
                        {
                            PlayTypewriterSound();
                            break;
                        }
                    }
                    lastLength = currentLength;
                }

                if (currentLength < totalChars && showCursor)
                {
                    label.text = fullText.Substring(0, currentLength) + "█";
                }
                else
                {
                    label.text = fullText.Substring(0, currentLength);
                }

                if (currentLength >= totalChars)
                {
                    if (_activeTypewriters.TryGetValue(label, out var s) && s != null)
                    {
                        s.Pause();
                        _activeTypewriters.Remove(label);
                    }
                    onComplete?.Invoke();
                }
            }).Every(0);

            _activeTypewriters[label] = schedule;
        }

        /// <summary>
        /// Interrompe todas as animações de digitação ativas.
        /// </summary>
        public void StopAllTypewriters()
        {
            foreach (var kvp in _activeTypewriters)
            {
                kvp.Value?.Pause();
            }
            _activeTypewriters.Clear();
            if (audioSource != null)
            {
                audioSource.Stop();
            }
        }

        /// <summary>
        /// Pula todas as animações de digitação ativas, interrompendo os agendamentos.
        /// </summary>
        public void SkipAllTypewriters()
        {
            StopAllTypewriters();
        }

        /// <summary>
        /// Altera dinamicamente a variante de estilo do log do terminal (ex: log-dispatch, log-alert, log-warning, log-system).
        /// </summary>
        public void SetLogVariantClass(string className)
        {
            if (dynamicLogEntry == null) return;

            dynamicLogEntry.RemoveFromClassList("log-system");
            dynamicLogEntry.RemoveFromClassList("log-dispatch");
            dynamicLogEntry.RemoveFromClassList("log-warning");
            dynamicLogEntry.RemoveFromClassList("log-alert");

            if (!string.IsNullOrEmpty(className))
            {
                dynamicLogEntry.AddToClassList(className);
            }
        }

        /// <summary>
        /// Registra uma mensagem personalizada no terminal inferior com efeito typewriter e estilo.
        /// </summary>
        public void LogMessage(string message, string logStyleClass = "log-system", float speed = -1f)
        {
            if (dynamicLogEntry == null || string.IsNullOrEmpty(message)) return;

            SetLogVariantClass(logStyleClass);
            string sanitized = SanitizeRetroText(message);

            if (string.Equals(_lastLogText, sanitized, StringComparison.Ordinal) && dynamicLogEntry.text == sanitized)
            {
                return;
            }

            _lastLogText = sanitized;
            float actualSpeed = speed > 0f ? speed : logTypewriterSpeed;

            if (enableTypewriter && gameObject.activeInHierarchy && isActiveAndEnabled && dynamicLogEntry.panel != null)
            {
                PlayTypewriter(dynamicLogEntry, sanitized, actualSpeed, showCursor: true);
            }
            else
            {
                dynamicLogEntry.text = sanitized;
            }
        }

        /// <summary>
        /// Animação de interpolação sincronizada entre o preenchimento de background e os valores numéricos (com curva EaseOutCubic idêntica à urna).
        /// </summary>
        public void AnimateStatsInterpolation(
            float targetClimate,
            float targetEconomy,
            float targetRelations,
            float targetPeople,
            float targetCorruption,
            float duration = -1f)
        {
            float actualDuration = duration > 0f ? duration : statsInterpolationDuration;
            float startClimate = curNature;
            float startEconomy = curEconomy;
            float startRelations = curRelations;
            float startPeople = curPeople;
            float startCorruption = curCorruption;
            float startTech = curWarTech;
            float startTroops = curWarTroops;
            float startWarProgress = curWarProgress;
            float startWarInvest = curWarInvest;

            // Se não houve alteração relevante entre os valores atuais e alvos, não precisa animar
            bool needsAnimation = Mathf.Abs(targetClimate - startClimate) >= 0.1f ||
                                  Mathf.Abs(targetEconomy - startEconomy) >= 0.1f ||
                                  Mathf.Abs(targetRelations - startRelations) >= 0.1f ||
                                  Mathf.Abs(targetPeople - startPeople) >= 0.1f ||
                                  Mathf.Abs(targetCorruption - startCorruption) >= 0.1f ||
                                  Mathf.Abs(targetWarTech - startTech) >= 0.1f ||
                                  Mathf.Abs(targetWarTroops - startTroops) >= 0.1f ||
                                  Mathf.Abs(targetWarProgress - startWarProgress) >= 0.1f ||
                                  Mathf.Abs(targetWarInvest - startWarInvest) >= 0.01f;

            // Os números da guerra (porcentagens) contam mais devagar para dar para acompanhar
            bool warChanged = Mathf.Abs(targetWarTech - startTech) >= 0.1f ||
                              Mathf.Abs(targetWarTroops - startTroops) >= 0.1f ||
                              Mathf.Abs(targetWarProgress - startWarProgress) >= 0.1f ||
                              Mathf.Abs(targetWarInvest - startWarInvest) >= 0.01f;
            if (warChanged) actualDuration = Mathf.Max(actualDuration, 0.9f);

            if (!needsAnimation)
            {
                curNature = targetClimate;
                curEconomy = targetEconomy;
                curRelations = targetRelations;
                curPeople = targetPeople;
                curCorruption = targetCorruption;
                curWarTech = targetWarTech;
                curWarTroops = targetWarTroops;
                curWarProgress = targetWarProgress;
                curWarInvest = targetWarInvest;
                ApplyVisualValues();
                return;
            }

            StopStatsInterpolation();

            if (root == null || root.panel == null || !gameObject.activeInHierarchy || actualDuration <= 0.001f)
            {
                curNature = targetClimate;
                curEconomy = targetEconomy;
                curRelations = targetRelations;
                curPeople = targetPeople;
                curCorruption = targetCorruption;
                curWarTech = targetWarTech;
                curWarTroops = targetWarTroops;
                curWarProgress = targetWarProgress;
                curWarInvest = targetWarInvest;
                ApplyVisualValues();
                return;
            }

            float startTime = Time.unscaledTime;

            _statsInterpolationSchedule = root.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - startTime;
                float normalized = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, actualDuration));

                // Easing suave (EaseOutCubic) idêntico à UI da urna
                float t = 1f - Mathf.Pow(1f - normalized, 3f);

                curNature = Mathf.Lerp(startClimate, targetClimate, t);
                curEconomy = Mathf.Lerp(startEconomy, targetEconomy, t);
                curRelations = Mathf.Lerp(startRelations, targetRelations, t);
                curPeople = Mathf.Lerp(startPeople, targetPeople, t);
                curCorruption = Mathf.Lerp(startCorruption, targetCorruption, t);
                curWarTech = Mathf.Lerp(startTech, targetWarTech, t);
                curWarTroops = Mathf.Lerp(startTroops, targetWarTroops, t);
                curWarProgress = Mathf.Lerp(startWarProgress, targetWarProgress, t);
                curWarInvest = Mathf.Lerp(startWarInvest, targetWarInvest, t);

                ApplyVisualValues();

                if (normalized >= 1f)
                {
                    StopStatsInterpolation();
                }
            }).Every(0);
        }

        /// <summary>
        /// Interrompe qualquer interpolação de atributos/stats em andamento.
        /// </summary>
        public void StopStatsInterpolation()
        {
            if (_statsInterpolationSchedule != null)
            {
                _statsInterpolationSchedule.Pause();
                _statsInterpolationSchedule = null;
            }
        }

        /// <summary>
        /// Normaliza e remove diacríticos/acentos e caracteres especiais não suportados nativamente
        /// pela fonte RETROTECH (8-bit ASCII), evitando acionamento de fonte de fallback do TextCore
        /// que causa deslocamento vertical / offsets de altura indesejados nas linhas de texto.
        /// </summary>
        public static string SanitizeRetroText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            text = text.Replace('•', '-').Replace('—', '-').Replace('–', '-');

            string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(normalized.Length);

            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (category != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }
    }
}
