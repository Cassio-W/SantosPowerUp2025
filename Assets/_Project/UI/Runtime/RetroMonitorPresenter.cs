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
    public partial class RetroMonitorPresenter : MonoBehaviour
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
        private VisualElement appNature, appEconomy, appRelations, appPeople, appCorruption;
        private VisualElement hoverTagNature, hoverTagEconomy, hoverTagRelations, hoverTagPeople, hoverTagCorruption;
        private bool wasHoveringGovNature, wasHoveringGovEconomy, wasHoveringGovRelations, wasHoveringGovPeople, wasHoveringGovCorruption;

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
        private Label electionScoreLabel;
        private Label electionThresholdLabel;
        private VisualElement electionScoreFill;
        private VisualElement electionScorePreview;
        private Label electionFundsBig;
        private Label electionFundsDelta;
        private Label electionConvertStatus;
        private Button btnElectionConvert;
        private Button btnElectionInfo;
        private VisualElement tooltipElectionConvert;
        private VisualElement tooltipElectionFillEconomy;
        private VisualElement tooltipElectionPreviewEconomy;
        private Label tooltipElectionValueEconomy;
        private Label tooltipElectionDeltaEconomy;
        private VisualElement tooltipElectionFillCorruption;
        private VisualElement tooltipElectionPreviewCorruption;
        private Label tooltipElectionValueCorruption;
        private Label tooltipElectionDeltaCorruption;
        private VisualElement tooltipElectionInfo;
        private Label tooltipElectionInfoText;

        private ElectionSnapshot currentElectionSnapshot = ElectionSnapshot.Inactive;
        private MonitorTab activeTab = MonitorTab.Government;
        private bool wasElectionActive = false;
        private bool wasConversionUnlocked = false;
        private bool isHoveringElectionConvert = false;
        private bool isHoveringElectionInfo = false;
        private bool wasShowingElectionConvertTip = false;
        private bool wasShowingElectionInfo = false;
        private int lastElectionVisibleScore = -1;
        private int lastElectionFunds = -1;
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
        private readonly List<VisualElement> warTechPreviews = new List<VisualElement>();
        private readonly List<VisualElement> warTroopsPreviews = new List<VisualElement>();
        private VisualElement warInvestFill, warInvestPreview;
        private Label arrowWarTech, arrowWarTroops;
        private Label warInvestCounter;
        private Button btnInvestTech, btnInvestTroops, btnWarInfo;

        private VisualElement tooltipInvestTech, tooltipInvestTroops, tooltipWarInfo;
        private VisualElement tooltipFillEconomy, tooltipFillPeople;
        private VisualElement tooltipPreviewEconomy, tooltipPreviewPeople;
        private Label tooltipValueEconomy, tooltipValuePeople;
        private Label tooltipDeltaEconomy, tooltipDeltaPeople;
        private Label tooltipWarInfoText;

        private WarSnapshot currentWarSnapshot = WarSnapshot.Inactive;
        private bool isWarTabActive = false;
        private bool wasWarActive = false;
        private bool isHoveringTechBtn = false;
        private bool isHoveringTroopsBtn = false;
        private bool isHoveringWarInfo = false;
        private bool wasShowingTechTip = false;
        private bool wasShowingTroopsTip = false;
        private bool wasShowingWarInfo = false;
        private bool surrenderArmed = false;
        private int lastButtonClickFrame = -1;
        private string _lastEnemyName;
        private string electionInfoRichText;
        private string warInfoRichText;

        // Agendamentos UI Toolkit
        private readonly Dictionary<Label, IVisualElementScheduledItem> _activeTypewriters =
            new Dictionary<Label, IVisualElementScheduledItem>();
        private readonly Dictionary<VisualElement, IVisualElementScheduledItem> _activeReveals =
            new Dictionary<VisualElement, IVisualElementScheduledItem>();
        private readonly Dictionary<VisualElement, IVisualElementScheduledItem> _activeContainerTypewriters =
            new Dictionary<VisualElement, IVisualElementScheduledItem>();
        private readonly Dictionary<VisualElement, IVisualElementScheduledItem> _activeBlinks =
            new Dictionary<VisualElement, IVisualElementScheduledItem>();
        private enum RevealItemKind
        {
            Text,
            BarBottomUp,
            BarLeftToRight,
            BarSegment
        }

        private struct RevealItem
        {
            public RevealItemKind Kind;
            public TextElement TextEl;
            public VisualElement FillEl;
            public int Weight;
            public float TargetPercent;
        }

        private readonly Dictionary<VisualElement, (VisualElement row, VisualElement below)> _scanCurtains =
            new Dictionary<VisualElement, (VisualElement row, VisualElement below)>();
        private readonly Dictionary<VisualElement, List<RevealItem>> _revealItems =
            new Dictionary<VisualElement, List<RevealItem>>();
        private readonly Dictionary<TextElement, string> _originalTexts =
            new Dictionary<TextElement, string>();
        private readonly HashSet<TextElement> _typingTextElements =
            new HashSet<TextElement>();
        private readonly Dictionary<Label, string> _displayedTexts =
            new Dictionary<Label, string>();
        private VisualElement _cachedRoot;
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
                isHoveringWarInfo = false;
                isHoveringElectionConvert = false;
                isHoveringElectionInfo = false;
                wasShowingTechTip = false;
                wasShowingTroopsTip = false;
                wasShowingWarInfo = false;
                wasShowingElectionConvertTip = false;
                wasShowingElectionInfo = false;
                wasHoveringGovNature = wasHoveringGovEconomy = wasHoveringGovRelations = wasHoveringGovPeople = wasHoveringGovCorruption = false;
                isHoldingConvert = false;
                SetClass(btnElectionConvert, "pressed", false);
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
                SetElementVisible(tooltipWarInfo, false);
                SetElementVisible(tooltipElectionConvert, false);
                SetElementVisible(tooltipElectionInfo, false);
                CancelHoverReveals();
                HideWarPreviews();
                HideElectionPreviews();
                CloseStatDetailImmediate();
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
            CloseStatDetailImmediate();
            StopAllTypewriters();
            StopStatsInterpolation();
        }

        private void OnDestroy()
        {
            CloseStatDetailImmediate();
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

            if (_cachedRoot == uiDocument.rootVisualElement) return;

            CancelAllReveals();
            StopAllBlinks();
            _scanCurtains.Clear();
            _revealItems.Clear();
            _originalTexts.Clear();
            _typingTextElements.Clear();

            _cachedRoot = uiDocument.rootVisualElement;
            root = _cachedRoot;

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
            appCorruption = root.Q<VisualElement>("corruption-pillar");

            hoverTagNature = root.Q<VisualElement>("hover-tag-nature");
            hoverTagEconomy = root.Q<VisualElement>("hover-tag-economy");
            hoverTagRelations = root.Q<VisualElement>("hover-tag-relations");
            hoverTagPeople = root.Q<VisualElement>("hover-tag-people");
            hoverTagCorruption = root.Q<VisualElement>("hover-tag-corruption");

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
            electionScoreLabel = root.Q<Label>("election-score-label");
            electionThresholdLabel = root.Q<Label>("election-threshold-label");
            electionScoreFill = root.Q<VisualElement>("election-score-fill");
            electionScorePreview = root.Q<VisualElement>("election-score-preview");
            electionFundsBig = root.Q<Label>("election-funds-big");
            electionFundsDelta = root.Q<Label>("election-funds-delta");
            electionConvertStatus = root.Q<Label>("election-convert-status");
            tooltipElectionConvert = root.Q<VisualElement>("tooltip-election-convert");
            tooltipElectionFillEconomy = root.Q<VisualElement>("tooltip-election-fill-economy");
            tooltipElectionPreviewEconomy = root.Q<VisualElement>("tooltip-election-preview-economy");
            tooltipElectionValueEconomy = root.Q<Label>("tooltip-election-value-economy");
            tooltipElectionDeltaEconomy = root.Q<Label>("tooltip-election-delta-economy");
            tooltipElectionFillCorruption = root.Q<VisualElement>("tooltip-election-fill-corruption");
            tooltipElectionPreviewCorruption = root.Q<VisualElement>("tooltip-election-preview-corruption");
            tooltipElectionValueCorruption = root.Q<Label>("tooltip-election-value-corruption");
            tooltipElectionDeltaCorruption = root.Q<Label>("tooltip-election-delta-corruption");
            tooltipElectionInfo = root.Q<VisualElement>("tooltip-election-info");
            tooltipElectionInfoText = root.Q<Label>("tooltip-election-info-text");
            electionInfoRichText =
                "<color=#bbf7d0><b>Populacao</b></color>, <color=#86efac><b>Fundos</b></color> e o desempenho no " +
                "<color=#4ade80><b>Debate</b></color> impulsionam sua elegibilidade. Ja a " +
                "<color=#22c55e><b>Corrupcao</b></color> pesa contra nas urnas.";
            if (tooltipElectionInfoText != null) tooltipElectionInfoText.text = electionInfoRichText;

            btnElectionInfo = root.Q<Button>("btn-election-info");
            RegisterHoverCallbacks(btnElectionInfo, hovered => isHoveringElectionInfo = hovered);

            btnElectionConvert = root.Q<Button>("btn-election-convert");
            if (btnElectionConvert != null)
            {
                btnElectionConvert.userData = (Action)OnElectionConvertClicked;
                btnElectionConvert.clicked -= OnElectionConvertClicked;
                btnElectionConvert.clicked += OnElectionConvertClicked;
                RegisterHoverCallbacks(btnElectionConvert, hovered => isHoveringElectionConvert = hovered);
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
            CacheSegments(warTechPreviews, "war-bar-tech", "war-level-seg-preview");
            CacheSegments(warTroopsPreviews, "war-bar-troops", "war-level-seg-preview");
            warInvestFill = root.Q<VisualElement>("war-invest-fill");
            warInvestPreview = root.Q<VisualElement>("war-invest-preview");
            arrowWarTech = root.Q<Label>("arrow-war-tech");
            arrowWarTroops = root.Q<Label>("arrow-war-troops");
            warInvestCounter = root.Q<Label>("war-invest-counter");

            tooltipWarInfo = root.Q<VisualElement>("tooltip-war-info");
            tooltipWarInfoText = root.Q<Label>("tooltip-war-info-text");
            warInfoRichText = BuildWarInfoRichText(PlayerCountryName);
            if (tooltipWarInfoText != null) tooltipWarInfoText.text = warInfoRichText;

            btnWarInfo = root.Q<Button>("btn-war-info");
            RegisterHoverCallbacks(btnWarInfo, hovered => isHoveringWarInfo = hovered);

            // Tooltips visuais dos botões de investir (+)
            tooltipInvestTech = root.Q<VisualElement>("tooltip-invest-tech");
            tooltipFillEconomy = root.Q<VisualElement>("tooltip-fill-economy");
            tooltipPreviewEconomy = root.Q<VisualElement>("tooltip-preview-economy");
            tooltipValueEconomy = root.Q<Label>("tooltip-value-economy");
            tooltipDeltaEconomy = root.Q<Label>("tooltip-delta-economy");

            tooltipInvestTroops = root.Q<VisualElement>("tooltip-invest-troops");
            tooltipFillPeople = root.Q<VisualElement>("tooltip-fill-people");
            tooltipPreviewPeople = root.Q<VisualElement>("tooltip-preview-people");
            tooltipValuePeople = root.Q<Label>("tooltip-value-people");
            tooltipDeltaPeople = root.Q<Label>("tooltip-delta-people");

            btnInvestTech = root.Q<Button>("btn-invest-tech");
            if (btnInvestTech != null)
            {
                btnInvestTech.userData = (Action)OnInvestTechClicked;
                btnInvestTech.clicked -= OnInvestTechClicked;
                btnInvestTech.clicked += OnInvestTechClicked;
                RegisterHoverCallbacks(btnInvestTech, hovered => isHoveringTechBtn = hovered);
            }

            btnInvestTroops = root.Q<Button>("btn-invest-troops");
            if (btnInvestTroops != null)
            {
                btnInvestTroops.userData = (Action)OnInvestTroopsClicked;
                btnInvestTroops.clicked -= OnInvestTroopsClicked;
                btnInvestTroops.clicked += OnInvestTroopsClicked;
                RegisterHoverCallbacks(btnInvestTroops, hovered => isHoveringTroopsBtn = hovered);
            }

            CacheStatDetailElements();
        }

        private static void RegisterHoverCallbacks(VisualElement el, Action<bool> onHoverChanged)
        {
            if (el == null || onHoverChanged == null) return;
            el.RegisterCallback<PointerEnterEvent>(_ => onHoverChanged(true));
            el.RegisterCallback<MouseOverEvent>(_ => onHoverChanged(true));
            el.RegisterCallback<PointerLeaveEvent>(_ => onHoverChanged(false));
            el.RegisterCallback<MouseOutEvent>(_ => onHoverChanged(false));
        }

        private static string BuildWarInfoRichText(string countryName)
        {
            string c = string.IsNullOrEmpty(countryName) ? "Brasil" : SanitizeRetroText(countryName);
            return "<color=#bbf7d0><b>Tecnologia</b></color> e <color=#bbf7d0><b>Tropas</b></color> decidem o avanco do " +
                   $"<color=#4ade80><b>{c}</b></color>. Invista <color=#86efac><b>Economia</b></color> e " +
                   "<color=#86efac><b>Populacao</b></color> para superar o <color=#16a34a><b>Inimigo</b></color>.";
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

            bool changed = activeTab != target;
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
                isHoveringWarInfo = false;
                wasShowingTechTip = false;
                wasShowingTroopsTip = false;
                wasShowingWarInfo = false;
                CancelRetroReveal(tooltipInvestTech);
                CancelRetroReveal(tooltipInvestTroops);
                CancelRetroReveal(tooltipWarInfo);
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
                SetElementVisible(tooltipWarInfo, false);
                HideWarPreviews();
            }

            if (activeTab != MonitorTab.Election)
            {
                isHoldingConvert = false;
                isHoveringElectionConvert = false;
                isHoveringElectionInfo = false;
                wasShowingElectionConvertTip = false;
                wasShowingElectionInfo = false;
                CancelRetroReveal(tooltipElectionConvert);
                CancelRetroReveal(tooltipElectionInfo);
                SetClass(btnElectionConvert, "pressed", false);
                SetElementVisible(tooltipElectionConvert, false);
                SetElementVisible(tooltipElectionInfo, false);
                HideElectionPreviews();
            }

            if (activeTab != MonitorTab.Government)
            {
                wasHoveringGovNature = wasHoveringGovEconomy = wasHoveringGovRelations = wasHoveringGovPeople = wasHoveringGovCorruption = false;
                CancelRetroReveal(hoverTagNature);
                CancelRetroReveal(hoverTagEconomy);
                CancelRetroReveal(hoverTagRelations);
                CancelRetroReveal(hoverTagPeople);
                CancelRetroReveal(hoverTagCorruption);
                CloseStatDetailImmediate();
            }

            if (changed && Application.isPlaying)
            {
                VisualElement ws = activeTab == MonitorTab.Government
                    ? mainWorkspace
                    : (activeTab == MonitorTab.War ? warWorkspace : electionWorkspace);
                PlayRetroReveal(ws, isView: true);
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

            if (!active)
            {
                lastElectionVisibleScore = -1;
                lastElectionFunds = -1;
                return;
            }

            if (currentElectionSnapshot.IsConversionUnlocked && !wasConversionUnlocked)
            {
                wasConversionUnlocked = true;
                LogMessage("> [ELEICAO 2029] Conversao de Fundo de Campanha liberada na aba CAMPANHA 2029.", "log-positive");
            }

            bool hasPrevElection = lastElectionVisibleScore >= 0 && lastElectionFunds >= 0;
            int prevScore = lastElectionVisibleScore;
            int prevFunds = lastElectionFunds;
            int curScore = currentElectionSnapshot.VisibleScore;
            int curFunds = currentElectionSnapshot.CampaignFunds;
            lastElectionVisibleScore = curScore;
            lastElectionFunds = curFunds;

            if (hasPrevElection && activeTab == MonitorTab.Election && gameObject.activeInHierarchy)
            {
                if (curScore != prevScore)
                {
                    if (electionScorePreview != null && currentElectionSnapshot.Threshold > 0)
                    {
                        float pPct = Mathf.Clamp01((float)prevScore / currentElectionSnapshot.Threshold) * 100f;
                        float cPct = Mathf.Clamp01((float)curScore / currentElectionSnapshot.Threshold) * 100f;
                        float minPct = Mathf.Min(pPct, cPct);
                        float widthPct = Mathf.Clamp(Mathf.Max(3f, Mathf.Abs(cPct - pPct)), 0f, 100f - minPct);
                        electionScorePreview.style.left = Length.Percent(minPct);
                        electionScorePreview.style.width = Length.Percent(widthPct);
                        SetElementVisible(electionScorePreview, widthPct > 0f);
                        PlayRetroBlink(electionScorePreview, 0.72f, 0.085f, hideWhenDone: true);
                    }
                    PlayRetroBlink(electionScoreLabel, 0.72f, 0.085f, hideWhenDone: false);
                }

                if (curFunds != prevFunds)
                {
                    PlayRetroBlink(electionFundsBig, 0.72f, 0.085f, hideWhenDone: false);
                }
            }

            if (electionRivalName != null)
            {
                string display = !string.IsNullOrEmpty(rivalDisplayName)
                    ? rivalDisplayName
                    : (!string.IsNullOrEmpty(currentElectionSnapshot.RivalDisplayName)
                        ? currentElectionSnapshot.RivalDisplayName
                        : "OPOSICAO");
                SetTextSafe(electionRivalName, SanitizeRetroText(display).ToUpperInvariant());
            }

            SetTextSafe(electionScoreLabel, currentElectionSnapshot.VisibleScore.ToString());
            SetTextSafe(electionThresholdLabel, currentElectionSnapshot.Threshold.ToString());
            SetTextSafe(electionFundsBig, currentElectionSnapshot.CampaignFunds.ToString());
            SetTextSafe(electionFundsDelta, $"+{currentElectionSnapshot.FundsPerConversion}");

            if (electionScoreFill != null)
            {
                float ratio = currentElectionSnapshot.Threshold > 0
                    ? Mathf.Clamp01((float)currentElectionSnapshot.VisibleScore / currentElectionSnapshot.Threshold)
                    : 0f;
                electionScoreFill.style.width = new Length(ratio * 100f, LengthUnit.Percent);
                SetClass(electionScoreFill, "score-winning", currentElectionSnapshot.VisibleScore > currentElectionSnapshot.Threshold);
            }

            SetTextSafe(tooltipElectionDeltaEconomy, $"-{currentElectionSnapshot.EconomyCostPerConversion}%");
            SetTextSafe(tooltipElectionDeltaCorruption, $"+{currentElectionSnapshot.CorruptionPerConversion}%");

            if (btnElectionConvert != null)
            {
                SetTextSafe(btnElectionConvert, "CONVERTER ECO -> FUNDOS");
                SetClass(btnElectionConvert, "btn-disabled", !currentElectionSnapshot.CanConvert);
            }

            if (electionConvertStatus != null)
            {
                bool blocked = !currentElectionSnapshot.CanConvert;
                SetElementVisible(electionConvertStatus, blocked);
                if (blocked)
                {
                    SetTextSafe(electionConvertStatus, SanitizeRetroText(currentElectionSnapshot.ConvertBlockReason).ToUpperInvariant());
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

            if (_typingTextElements.Contains(warPcPlayerName) || _typingTextElements.Contains(warPcEnemyName))
            {
                SetTextSafe(warPcPlayerName, PlayerCountryName);
                SetTextSafe(warPcEnemyName, enemy);
            }
            else
            {
                PlayTypewriter(warPcPlayerName, PlayerCountryName, logTypewriterSpeed, showCursor: false);
                PlayTypewriter(warPcEnemyName, enemy, logTypewriterSpeed, showCursor: false);
            }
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

            SetTextSafe(tooltipDeltaEconomy, $"-{currentWarSnapshot.InvestmentCost}%");
            SetTextSafe(tooltipDeltaPeople, $"-{currentWarSnapshot.InvestmentCost}%");
            SetTextSafe(warInvestCounter, $"{currentWarSnapshot.RemainingInvestmentClicks} / {currentWarSnapshot.MaxInvestmentClicks}");
            warInfoRichText = BuildWarInfoRichText(PlayerCountryName);
            SetTextSafe(tooltipWarInfoText, warInfoRichText);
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
            lastSnapshot = snapshot;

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
            float prevWarInvest = targetWarInvest;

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
                    prevWarInvest = targetWarInvest;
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
            float dWarInvest = targetWarInvest - prevWarInvest;

            if (lastReport != null && lastReport.impactsApplied != null)
            {
                dNature = lastReport.impactsApplied.climaticChanges;
                dEconomy = lastReport.impactsApplied.economy;
                dRelations = lastReport.impactsApplied.internationalRelations;
                dPeople = lastReport.impactsApplied.popularApproval;
                dCorruption = lastReport.impactsApplied.corruption;
            }

            // Exibe setas ▲ / ▼ com piscada rápida para mudanças aplicadas
            if (Mathf.Abs(dNature) >= 0.1f) ShowArrow(arrowNature, dNature, isCorruption: false, isPreview: false);
            if (Mathf.Abs(dEconomy) >= 0.1f) ShowArrow(arrowEconomy, dEconomy, isCorruption: false, isPreview: false);
            if (Mathf.Abs(dRelations) >= 0.1f) ShowArrow(arrowRelations, dRelations, isCorruption: false, isPreview: false);
            if (Mathf.Abs(dPeople) >= 0.1f) ShowArrow(arrowPeople, dPeople, isCorruption: false, isPreview: false);
            if (Mathf.Abs(dCorruption) >= 0.1f) ShowArrow(arrowCorruption, dCorruption, isCorruption: true, isPreview: false);
            if (Mathf.Abs(dWarTech) >= 0.1f) ShowArrow(arrowWarTech, dWarTech, isCorruption: false, isPreview: false);
            if (Mathf.Abs(dWarTroops) >= 0.1f) ShowArrow(arrowWarTroops, dWarTroops, isCorruption: false, isPreview: false);

            // Atualiza os valores de barra imediatamente (sem suavização)
            AnimateStatsInterpolation(targetNature, targetEconomy, targetRelations, targetPeople, targetCorruption, statsInterpolationDuration);

            // Piscada rápida no trecho alterado (todas as tabs)
            if (Mathf.Abs(dNature) >= 0.1f) TriggerGhost(ghostNature, prevNature, targetNature);
            if (Mathf.Abs(dEconomy) >= 0.1f) TriggerGhost(ghostEconomy, prevEconomy, targetEconomy);
            if (Mathf.Abs(dRelations) >= 0.1f) TriggerGhost(ghostRelations, prevRelations, targetRelations);
            if (Mathf.Abs(dPeople) >= 0.1f) TriggerGhost(ghostPeople, prevPeople, targetPeople);
            if (Mathf.Abs(dCorruption) >= 0.1f) TriggerGhost(ghostCorruption, prevCorruption, targetCorruption);

            if (Mathf.Abs(dWarTech) >= 0.1f) TriggerWarLevelChangeBlink(warTechSegments, warTechPreviews, prevWarTech, targetWarTech);
            if (Mathf.Abs(dWarTroops) >= 0.1f) TriggerWarLevelChangeBlink(warTroopsSegments, warTroopsPreviews, prevWarTroops, targetWarTroops);
            if (Mathf.Abs(dWarProgress) >= 0.1f)
            {
                PlayRetroBlink(dWarProgress > 0f ? warPcPlayerFill : warPcEnemyFill, 0.72f, 0.085f, hideWhenDone: false);
                PlayRetroBlink(dWarProgress > 0f ? warPcPlayerPercent : warPcEnemyPercent, 0.72f, 0.085f, hideWhenDone: false);
            }
            if (Mathf.Abs(dWarInvest) >= 0.1f) TriggerWarInvestChangeBlink(prevWarInvest, targetWarInvest);

            bool hasChange = Mathf.Abs(dNature) > 0.1f || Mathf.Abs(dEconomy) > 0.1f ||
                             Mathf.Abs(dRelations) > 0.1f || Mathf.Abs(dPeople) > 0.1f ||
                             Mathf.Abs(dCorruption) > 0.1f || Mathf.Abs(dWarTech) > 0.1f ||
                             Mathf.Abs(dWarTroops) > 0.1f || Mathf.Abs(dWarProgress) > 0.1f;

            if (hasChange && triggerGlitchOnChanges)
            {
                TriggerGlitch();
            }

            RefreshStatDetailIfOpen();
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

            ShowArrow(arrowNature, impacts.climaticChanges, isCorruption: false, isPreview: true);
            ShowArrow(arrowEconomy, impacts.economy, isCorruption: false, isPreview: true);
            ShowArrow(arrowRelations, impacts.internationalRelations, isCorruption: false, isPreview: true);
            ShowArrow(arrowPeople, impacts.popularApproval, isCorruption: false, isPreview: true);
            ShowArrow(arrowCorruption, impacts.corruption, isCorruption: true, isPreview: true);
        }

        public void ClearPreviewImpacts()
        {
            EnsureReferences();
            CacheElements();

            HideArrowImmediate(arrowNature);
            HideArrowImmediate(arrowEconomy);
            HideArrowImmediate(arrowRelations);
            HideArrowImmediate(arrowPeople);
            HideArrowImmediate(arrowCorruption);
        }

        private void TriggerGhost(VisualElement ghostEl, float fromVal, float toVal)
        {
            if (ghostEl == null) return;
            float clampedFrom = Mathf.Clamp(fromVal, 0f, 100f);
            float clampedTo = Mathf.Clamp(toVal, 0f, 100f);
            float low = Mathf.Min(clampedFrom, clampedTo);
            float delta = Mathf.Max(3f, Mathf.Abs(clampedTo - clampedFrom));
            ghostEl.style.bottom = Length.Percent(low);
            ghostEl.style.height = Length.Percent(Mathf.Min(delta, 100f - low));
            SetElementVisible(ghostEl, true);
            PlayRetroBlink(ghostEl, 0.72f, 0.085f, hideWhenDone: true);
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

            float blinkAlpha = (Mathf.FloorToInt(Time.unscaledTime / 0.35f) % 2 == 0) ? 1f : 0.15f;

            if (Application.isPlaying && activeTab == MonitorTab.Government && isInteractable)
            {
                UpdateGovHoverTags();
            }

            if (Application.isPlaying && isWarTabActive && isInteractable)
            {
                bool showTech = btnInvestTech != null && (isHoveringTechBtn || btnInvestTech.ClassListContains("hovered"));
                bool showTroops = btnInvestTroops != null && (isHoveringTroopsBtn || btnInvestTroops.ClassListContains("hovered"));
                bool showWarInfo = btnWarInfo != null && (isHoveringWarInfo || btnWarInfo.ClassListContains("hovered"));

                SetElementVisible(tooltipInvestTech, showTech);
                SetElementVisible(tooltipInvestTroops, showTroops);
                SetElementVisible(tooltipWarInfo, showWarInfo);

                UpdateWarHoverPreviews(showTech, showTroops, blinkAlpha);

                if (showTech && !wasShowingTechTip) PlayRetroReveal(tooltipInvestTech, isView: false);
                else if (!showTech && wasShowingTechTip) CancelRetroReveal(tooltipInvestTech);

                if (showTroops && !wasShowingTroopsTip) PlayRetroReveal(tooltipInvestTroops, isView: false);
                else if (!showTroops && wasShowingTroopsTip) CancelRetroReveal(tooltipInvestTroops);

                if (showWarInfo && !wasShowingWarInfo) PlayRetroReveal(tooltipWarInfo, isView: false);
                else if (!showWarInfo && wasShowingWarInfo) CancelRetroReveal(tooltipWarInfo);

                wasShowingTechTip = showTech;
                wasShowingTroopsTip = showTroops;
                wasShowingWarInfo = showWarInfo;
            }
            else if (Application.isPlaying)
            {
                if (wasShowingTechTip) CancelRetroReveal(tooltipInvestTech);
                if (wasShowingTroopsTip) CancelRetroReveal(tooltipInvestTroops);
                if (wasShowingWarInfo) CancelRetroReveal(tooltipWarInfo);
                wasShowingTechTip = wasShowingTroopsTip = wasShowingWarInfo = false;
                SetElementVisible(tooltipInvestTech, false);
                SetElementVisible(tooltipInvestTroops, false);
                SetElementVisible(tooltipWarInfo, false);
                HideWarPreviews();
            }

            if (Application.isPlaying && activeTab == MonitorTab.Election && isInteractable)
            {
                bool showConvertTip = btnElectionConvert != null && (isHoveringElectionConvert || btnElectionConvert.ClassListContains("hovered"));
                bool showElectionInfo = btnElectionInfo != null && (isHoveringElectionInfo || btnElectionInfo.ClassListContains("hovered"));

                SetElementVisible(tooltipElectionConvert, showConvertTip);
                SetElementVisible(tooltipElectionInfo, showElectionInfo);

                UpdateElectionHoverPreviews(showConvertTip, blinkAlpha);

                if (showConvertTip && !wasShowingElectionConvertTip) PlayRetroReveal(tooltipElectionConvert, isView: false);
                else if (!showConvertTip && wasShowingElectionConvertTip) CancelRetroReveal(tooltipElectionConvert);

                if (showElectionInfo && !wasShowingElectionInfo) PlayRetroReveal(tooltipElectionInfo, isView: false);
                else if (!showElectionInfo && wasShowingElectionInfo) CancelRetroReveal(tooltipElectionInfo);

                wasShowingElectionConvertTip = showConvertTip;
                wasShowingElectionInfo = showElectionInfo;
            }
            else if (Application.isPlaying)
            {
                if (wasShowingElectionConvertTip) CancelRetroReveal(tooltipElectionConvert);
                if (wasShowingElectionInfo) CancelRetroReveal(tooltipElectionInfo);
                wasShowingElectionConvertTip = wasShowingElectionInfo = false;
                SetElementVisible(tooltipElectionConvert, false);
                SetElementVisible(tooltipElectionInfo, false);
                HideElectionPreviews();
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
            ApplyHorizontalBar(tooltipElectionFillEconomy, tooltipElectionValueEconomy, curEconomy);
            ApplyHorizontalBar(tooltipElectionFillCorruption, tooltipElectionValueCorruption, curCorruption);
        }

        /// <summary>Barra geral da guerra (verde x vermelho) e as duas porcentagens, interpoladas juntas.</summary>
        private void ApplyWarProgress(float progress)
        {
            float clamped = Mathf.Clamp(progress, 0f, 100f);
            int shown = Mathf.RoundToInt(clamped);

            if (warPcPlayerFill != null) warPcPlayerFill.style.width = Length.Percent(clamped);
            if (warPcEnemyFill != null) warPcEnemyFill.style.width = Length.Percent(100f - clamped);
            SetTextSafe(warPcPlayerPercent, $"{shown}%");
            SetTextSafe(warPcEnemyPercent, $"{100 - shown}%");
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

        /// <summary>Barra vertical única de investimentos disponíveis.</summary>
        private void ApplyInvestBar(float remainingClicks)
        {
            if (warInvestFill == null) return;
            int max = currentWarSnapshot != null && currentWarSnapshot.MaxInvestmentClicks > 0
                ? currentWarSnapshot.MaxInvestmentClicks
                : 3;
            float pct = Mathf.Clamp01(remainingClicks / max) * 100f;
            warInvestFill.style.height = Length.Percent(pct);
        }

        private void ApplyHorizontalBar(VisualElement fill, Label label, float val)
        {
            if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp(val, 0f, 100f));
            SetTextSafe(label, $"{Mathf.RoundToInt(val)}%");
        }

        private void ApplyBar(VisualElement fill, Label label, VisualElement deadOverlay, float val)
        {
            if (fill != null)
            {
                fill.style.height = Length.Percent(Mathf.Clamp(val, 0f, 100f));
            }

            SetTextSafe(label, $"{Mathf.RoundToInt(val)}%");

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

        private void ShowArrow(Label arrow, float delta, bool isCorruption, bool isPreview)
        {
            if (arrow == null) return;

            StopRetroBlink(arrow, resetOpacity: false);

            if (Mathf.Abs(delta) < 0.1f)
            {
                HideArrowImmediate(arrow);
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

            bool isUp = delta > 0f;

            if (isPreview)
            {
                // Preview contínuo e lento na direção da seta (baixo->meio->alto ou vice-versa)
                PlayArrowStepMotion(arrow, isUp, duration: 0f, stepInterval: 0.36f);
            }
            else
            {
                // Impacto aplicado: passos discretos lentos na direção da seta e depois apaga
                PlayArrowStepMotion(arrow, isUp, duration: 1.44f, stepInterval: 0.24f, onComplete: () => HideArrowImmediate(arrow));
            }
        }

        private void HideArrowImmediate(Label arrow)
        {
            if (arrow == null) return;
            StopRetroBlink(arrow, resetOpacity: false);
            arrow.text = string.Empty;
            arrow.style.opacity = 0f;
            arrow.style.translate = StyleKeyword.Null;
            arrow.RemoveFromClassList("arrow-up");
            arrow.RemoveFromClassList("arrow-down");
            arrow.RemoveFromClassList("arrow-up-bad");
            arrow.RemoveFromClassList("arrow-down-good");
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

            int totalChars = fullText.Length;
            int lastLength = 0;
            float nextStepTime = Time.unscaledTime;

            var schedule = label.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextStepTime) return;

                int chunk = UnityEngine.Random.Range(1, 5);
                int currentLength = Mathf.Min(totalChars, lastLength + chunk);
                nextStepTime = Time.unscaledTime + UnityEngine.Random.Range(0.018f, 0.068f);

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
            CancelAllReveals();
            StopAllBlinks();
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

        private void PlayRetroBlink(VisualElement el, float duration, float interval, bool hideWhenDone, Action onComplete = null)
        {
            if (el == null || root == null || !gameObject.activeInHierarchy) return;

            StopRetroBlink(el, resetOpacity: false);

            float stepInterval = Mathf.Max(0.03f, interval);
            float startTime = Time.unscaledTime;
            el.style.opacity = 1f;

            var schedule = el.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - startTime;
                if (duration > 0f && elapsed >= duration)
                {
                    if (_activeBlinks.TryGetValue(el, out var s) && s != null)
                    {
                        s.Pause();
                        _activeBlinks.Remove(el);
                    }
                    if (hideWhenDone) SetElementVisible(el, false);
                    el.style.opacity = 1f;
                    onComplete?.Invoke();
                    return;
                }

                bool on = Mathf.FloorToInt(elapsed / stepInterval) % 2 == 0;
                el.style.opacity = on ? 1f : 0.15f;
            }).Every(0);

            _activeBlinks[el] = schedule;
        }

        private void PlayArrowStepMotion(VisualElement arrow, bool isUp, float duration, float stepInterval, Action onComplete = null)
        {
            if (arrow == null) return;
            StopRetroBlink(arrow, resetOpacity: false);

            float[] offsets = isUp ? new[] { 6f, 0f, -6f } : new[] { -6f, 0f, 6f };
            float startTime = Time.unscaledTime;
            arrow.style.opacity = 1f;
            arrow.style.translate = new StyleTranslate(new Translate(0f, offsets[0]));

            var schedule = arrow.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - startTime;
                if (duration > 0f && elapsed >= duration)
                {
                    if (_activeBlinks.TryGetValue(arrow, out var s) && s != null)
                    {
                        s.Pause();
                        _activeBlinks.Remove(arrow);
                    }
                    arrow.style.translate = StyleKeyword.Null;
                    onComplete?.Invoke();
                    return;
                }

                int step = Mathf.FloorToInt(elapsed / stepInterval) % 3;
                arrow.style.opacity = 1f;
                arrow.style.translate = new StyleTranslate(new Translate(0f, offsets[step]));
            }).Every(0);

            _activeBlinks[arrow] = schedule;
        }

        private void StopRetroBlink(VisualElement el, bool resetOpacity = true)
        {
            if (el == null) return;
            if (_activeBlinks.TryGetValue(el, out var s) && s != null)
            {
                s.Pause();
                _activeBlinks.Remove(el);
            }
            el.style.translate = StyleKeyword.Null;
            if (resetOpacity) el.style.opacity = 1f;
        }

        private void StopAllBlinks()
        {
            foreach (var kvp in _activeBlinks)
            {
                kvp.Value?.Pause();
                if (kvp.Key != null)
                {
                    kvp.Key.style.opacity = 1f;
                    kvp.Key.style.translate = StyleKeyword.Null;
                }
            }
            _activeBlinks.Clear();
        }

        private void TriggerWarLevelChangeBlink(List<VisualElement> segments, List<VisualElement> previews, float prevVal, float targetVal)
        {
            for (int i = 0; i < 4; i++)
            {
                float prevFill = Mathf.Clamp01((prevVal - i * WarSnapshot.LevelStep) / WarSnapshot.LevelStep);
                float curFill = Mathf.Clamp01((targetVal - i * WarSnapshot.LevelStep) / WarSnapshot.LevelStep);
                if (Mathf.Abs(curFill - prevFill) <= 0.001f) continue;

                if (curFill > prevFill && i < segments.Count && segments[i] != null)
                {
                    PlayRetroBlink(segments[i], 0.72f, 0.085f, hideWhenDone: false);
                }
                else if (curFill < prevFill && i < previews.Count && previews[i] != null)
                {
                    SetElementVisible(previews[i], true);
                    PlayRetroBlink(previews[i], 0.72f, 0.085f, hideWhenDone: true);
                }
            }
        }

        private void TriggerWarInvestChangeBlink(float prevInvest, float targetInvest)
        {
            if (warInvestPreview == null) return;
            int max = currentWarSnapshot != null && currentWarSnapshot.MaxInvestmentClicks > 0
                ? currentWarSnapshot.MaxInvestmentClicks
                : 3;
            float prevPct = Mathf.Clamp01(prevInvest / max) * 100f;
            float curPct = Mathf.Clamp01(targetInvest / max) * 100f;
            float minPct = Mathf.Min(prevPct, curPct);
            float diffPct = Mathf.Abs(prevPct - curPct);
            if (diffPct <= 0.1f) return;

            warInvestPreview.style.bottom = Length.Percent(minPct);
            warInvestPreview.style.height = Length.Percent(diffPct);
            PlayRetroBlink(warInvestPreview, 0.55f, 0.085f, hideWhenDone: true, () => ApplyInvestBar(curWarInvest));
        }

        private void SetTextSafe(TextElement el, string text)
        {
            if (el == null) return;
            string safe = text ?? string.Empty;
            _originalTexts[el] = safe;
            if (!_typingTextElements.Contains(el))
            {
                el.text = safe;
            }
        }

        private void UpdateGovHoverTags()
        {
            UpdateSingleGovHoverTag(appNature, hoverTagNature, ref wasHoveringGovNature);
            UpdateSingleGovHoverTag(appEconomy, hoverTagEconomy, ref wasHoveringGovEconomy);
            UpdateSingleGovHoverTag(appRelations, hoverTagRelations, ref wasHoveringGovRelations);
            UpdateSingleGovHoverTag(appPeople, hoverTagPeople, ref wasHoveringGovPeople);
            UpdateSingleGovHoverTag(appCorruption, hoverTagCorruption, ref wasHoveringGovCorruption);
        }

        private void UpdateSingleGovHoverTag(VisualElement card, VisualElement tag, ref bool wasHovered)
        {
            bool hovered = card != null && card.ClassListContains("hovered");
            if (hovered && !wasHovered && tag != null)
            {
                PlayRetroReveal(tag, isView: false);
            }
            else if (!hovered && wasHovered && tag != null)
            {
                CancelRetroReveal(tag);
            }
            wasHovered = hovered;
        }

        private void UpdateWarHoverPreviews(bool showTech, bool showTroops, float blinkAlpha)
        {
            if (currentWarSnapshot == null || !currentWarSnapshot.IsActive)
            {
                HideWarPreviews();
                return;
            }

            int cost = currentWarSnapshot.InvestmentCost;
            bool canTech = showTech && currentWarSnapshot.CanInvestTechnology;
            bool canTroops = showTroops && currentWarSnapshot.CanInvestTroops;

            UpdateTooltipLossPreview(tooltipFillEconomy, tooltipPreviewEconomy, tooltipDeltaEconomy, curEconomy, cost, canTech, blinkAlpha);
            UpdateTooltipLossPreview(tooltipFillPeople, tooltipPreviewPeople, tooltipDeltaPeople, curPeople, cost, canTroops, blinkAlpha);

            UpdateWarLevelPreview(warTechPreviews, curWarTech, canTech, blinkAlpha);
            UpdateWarLevelPreview(warTroopsPreviews, curWarTroops, canTroops, blinkAlpha);

            int rem = currentWarSnapshot.RemainingInvestmentClicks;
            int max = currentWarSnapshot.MaxInvestmentClicks > 0 ? currentWarSnapshot.MaxInvestmentClicks : 3;
            bool anyAvailableHover = canTech || canTroops;

            if (warInvestPreview != null && !_activeBlinks.ContainsKey(warInvestPreview))
            {
                if (anyAvailableHover && rem > 0)
                {
                    float stepPct = 100f / max;
                    float newPct = Mathf.Max(0f, (rem - 1f) / max * 100f);
                    if (warInvestFill != null) warInvestFill.style.height = Length.Percent(newPct);
                    warInvestPreview.style.bottom = Length.Percent(newPct);
                    warInvestPreview.style.height = Length.Percent(stepPct);
                    warInvestPreview.style.opacity = blinkAlpha;
                    SetElementVisible(warInvestPreview, true);
                }
                else
                {
                    SetElementVisible(warInvestPreview, false);
                    ApplyInvestBar(curWarInvest);
                }
            }

            if (warInvestCounter != null)
            {
                if (anyAvailableHover && rem > 0)
                {
                    SetTextSafe(warInvestCounter, $"{rem} -> {rem - 1}");
                    warInvestCounter.style.color = new StyleColor(new Color(0.53f, 0.94f, 0.67f, 1f));
                }
                else
                {
                    SetTextSafe(warInvestCounter, $"{rem} / {max}");
                    warInvestCounter.style.color = StyleKeyword.Null;
                }
            }
        }

        private static void UpdateTooltipLossPreview(
            VisualElement fillEl,
            VisualElement previewEl,
            Label deltaLabel,
            float currentValue,
            int cost,
            bool activePreview,
            float blinkAlpha)
        {
            if (fillEl == null || previewEl == null) return;

            if (!activePreview || cost <= 0 || currentValue <= 0f)
            {
                fillEl.style.width = Length.Percent(Mathf.Clamp(currentValue, 0f, 100f));
                SetElementVisible(previewEl, false);
                if (deltaLabel != null) SetElementVisible(deltaLabel, activePreview && cost > 0);
                return;
            }

            float clamped = Mathf.Clamp(currentValue, 0f, 100f);
            float loss = Mathf.Min(clamped, cost);
            float remain = Mathf.Max(0f, clamped - loss);
            float visualLoss = Mathf.Max(4f, loss);

            fillEl.style.width = Length.Percent(remain);
            previewEl.style.left = Length.Percent(remain);
            previewEl.style.width = Length.Percent(Mathf.Min(visualLoss, 100f - remain));
            SetElementVisible(previewEl, true);
            previewEl.style.opacity = blinkAlpha;
            if (deltaLabel != null) SetElementVisible(deltaLabel, true);
        }

        private void UpdateWarLevelPreview(List<VisualElement> previews, float points, bool active, float blinkAlpha)
        {
            int nextIndex = Mathf.Clamp(Mathf.FloorToInt(points / WarSnapshot.LevelStep), 0, previews.Count - 1);
            for (int i = 0; i < previews.Count; i++)
            {
                var p = previews[i];
                if (p == null || _activeBlinks.ContainsKey(p)) continue;
                bool show = active && i == nextIndex && points < StatBlock.MaxValue;
                SetElementVisible(p, show);
                if (show) p.style.opacity = blinkAlpha;
            }
        }

        private void HideWarPreviews()
        {
            SetElementVisible(tooltipPreviewEconomy, false);
            SetElementVisible(tooltipPreviewPeople, false);
            if (tooltipFillEconomy != null) tooltipFillEconomy.style.width = Length.Percent(Mathf.Clamp(curEconomy, 0f, 100f));
            if (tooltipFillPeople != null) tooltipFillPeople.style.width = Length.Percent(Mathf.Clamp(curPeople, 0f, 100f));

            for (int i = 0; i < warTechPreviews.Count; i++)
            {
                if (warTechPreviews[i] != null && !_activeBlinks.ContainsKey(warTechPreviews[i]))
                    SetElementVisible(warTechPreviews[i], false);
            }
            for (int i = 0; i < warTroopsPreviews.Count; i++)
            {
                if (warTroopsPreviews[i] != null && !_activeBlinks.ContainsKey(warTroopsPreviews[i]))
                    SetElementVisible(warTroopsPreviews[i], false);
            }
            if (warInvestPreview != null && !_activeBlinks.ContainsKey(warInvestPreview))
            {
                SetElementVisible(warInvestPreview, false);
                ApplyInvestBar(curWarInvest);
            }

            if (warInvestCounter != null && currentWarSnapshot != null && currentWarSnapshot.IsActive)
            {
                SetTextSafe(warInvestCounter, $"{currentWarSnapshot.RemainingInvestmentClicks} / {currentWarSnapshot.MaxInvestmentClicks}");
                warInvestCounter.style.color = StyleKeyword.Null;
            }
        }

        private void UpdateElectionHoverPreviews(bool showConvertTip, float blinkAlpha)
        {
            if (currentElectionSnapshot == null || !currentElectionSnapshot.IsActive)
            {
                HideElectionPreviews();
                return;
            }

            bool canConvert = showConvertTip && currentElectionSnapshot.CanConvert;
            int ecoCost = currentElectionSnapshot.EconomyCostPerConversion;
            int corrGain = currentElectionSnapshot.CorruptionPerConversion;
            int fundsGain = currentElectionSnapshot.FundsPerConversion;

            UpdateTooltipLossPreview(
                tooltipElectionFillEconomy,
                tooltipElectionPreviewEconomy,
                tooltipElectionDeltaEconomy,
                curEconomy,
                ecoCost,
                canConvert,
                blinkAlpha);

            if (tooltipElectionFillCorruption != null && tooltipElectionPreviewCorruption != null)
            {
                float corrClamped = Mathf.Clamp(curCorruption, 0f, 100f);
                tooltipElectionFillCorruption.style.width = Length.Percent(corrClamped);
                if (canConvert && corrGain > 0 && corrClamped < 100f)
                {
                    float gainWidth = Mathf.Clamp(Mathf.Max(4f, corrGain), 0f, 100f - corrClamped);
                    tooltipElectionPreviewCorruption.style.left = Length.Percent(corrClamped);
                    tooltipElectionPreviewCorruption.style.width = Length.Percent(gainWidth);
                    SetElementVisible(tooltipElectionPreviewCorruption, true);
                    tooltipElectionPreviewCorruption.style.opacity = blinkAlpha;
                }
                else
                {
                    SetElementVisible(tooltipElectionPreviewCorruption, false);
                }
                if (tooltipElectionDeltaCorruption != null)
                    SetElementVisible(tooltipElectionDeltaCorruption, canConvert && corrGain > 0);
            }

            if (electionFundsDelta != null)
            {
                SetElementVisible(electionFundsDelta, canConvert);
                if (canConvert) electionFundsDelta.style.opacity = blinkAlpha;
            }

            if (electionScorePreview != null && !_activeBlinks.ContainsKey(electionScorePreview))
            {
                if (canConvert && currentElectionSnapshot.Threshold > 0)
                {
                    float basePct = Mathf.Clamp01((float)currentElectionSnapshot.VisibleScore / currentElectionSnapshot.Threshold) * 100f;
                    float gainPct = Mathf.Clamp(Mathf.Max(3f, (float)fundsGain / currentElectionSnapshot.Threshold * 100f), 0f, 100f - basePct);
                    electionScorePreview.style.left = Length.Percent(basePct);
                    electionScorePreview.style.width = Length.Percent(gainPct);
                    SetElementVisible(electionScorePreview, gainPct > 0f);
                    electionScorePreview.style.opacity = blinkAlpha;
                }
                else
                {
                    SetElementVisible(electionScorePreview, false);
                }
            }
        }

        private void HideElectionPreviews()
        {
            SetElementVisible(tooltipElectionPreviewEconomy, false);
            SetElementVisible(tooltipElectionPreviewCorruption, false);
            SetElementVisible(electionFundsDelta, false);
            if (electionScorePreview != null && !_activeBlinks.ContainsKey(electionScorePreview))
                SetElementVisible(electionScorePreview, false);
            if (tooltipElectionFillEconomy != null)
                tooltipElectionFillEconomy.style.width = Length.Percent(Mathf.Clamp(curEconomy, 0f, 100f));
            if (tooltipElectionFillCorruption != null)
                tooltipElectionFillCorruption.style.width = Length.Percent(Mathf.Clamp(curCorruption, 0f, 100f));
        }

        private void PlayRetroReveal(VisualElement container, bool isView = false, Action onComplete = null, float speedMultiplier = 1f)
        {
            if (container == null || root == null || !gameObject.activeInHierarchy)
            {
                onComplete?.Invoke();
                return;
            }

            float speed = Mathf.Max(0.25f, speedMultiplier);

            CancelRetroReveal(container, restoreText: true);

            if (!_scanCurtains.TryGetValue(container, out var curtains) || curtains.row == null || curtains.below == null || curtains.row.parent != container)
            {
                var bg = new StyleColor(new Color(4f / 255f, 16f / 255f, 8f / 255f, 1f));
                var rowC = new VisualElement { name = "retro-scan-curtain-row" };
                rowC.pickingMode = PickingMode.Ignore;
                rowC.style.position = Position.Absolute;
                rowC.style.backgroundColor = bg;

                var belowC = new VisualElement { name = "retro-scan-curtain-below" };
                belowC.pickingMode = PickingMode.Ignore;
                belowC.style.position = Position.Absolute;
                belowC.style.backgroundColor = bg;

                container.Add(rowC);
                container.Add(belowC);
                curtains = (rowC, belowC);
                _scanCurtains[container] = curtains;
            }

            var items = CollectRevealItems(container, isView);
            _revealItems[container] = items;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.TextEl != null)
                {
                    var te = item.TextEl;
                    te.enableRichText = true;
                    string fullText = GetRevealFullText(te);
                    _originalTexts[te] = fullText;
                    _typingTextElements.Add(te);
                    te.text = BuildFixedRichTypewriterText(fullText, 0);
                    te.style.visibility = Visibility.Hidden;
                }
                else if (item.FillEl != null)
                {
                    item.FillEl.style.visibility = Visibility.Hidden;
                    if (item.Kind == RevealItemKind.BarBottomUp)
                        item.FillEl.style.height = Length.Percent(0f);
                    else if (item.Kind == RevealItemKind.BarLeftToRight)
                        item.FillEl.style.width = Length.Percent(0f);
                }
            }

            if (isView)
            {
                int rows = 14;
                int cols = 10;
                int totalCells = rows * cols;
                float rowHeightPct = 100f / rows;

                curtains.row.BringToFront();
                curtains.below.BringToFront();
                curtains.row.style.borderLeftWidth = StyleKeyword.Null;
                curtains.row.style.borderLeftColor = StyleKeyword.Null;
                curtains.row.style.display = DisplayStyle.Flex;
                curtains.row.style.top = Length.Percent(0f);
                curtains.row.style.height = Length.Percent(rowHeightPct);
                curtains.row.style.left = Length.Percent(0f);
                curtains.row.style.right = 0f;

                curtains.below.style.display = DisplayStyle.Flex;
                curtains.below.style.top = Length.Percent(rowHeightPct);
                curtains.below.style.bottom = 0f;
                curtains.below.style.left = 0f;
                curtains.below.style.right = 0f;

                int cellCursor = 0;
                float nextStepTime = Time.unscaledTime;
                int maxViewStep = Mathf.Max(2, Mathf.RoundToInt(8f * speed));

                var schedule = container.schedule.Execute(() =>
                {
                    if (Time.unscaledTime < nextStepTime) return;

                    cellCursor = Mathf.Min(totalCells, cellCursor + UnityEngine.Random.Range(1, maxViewStep));
                    nextStepTime = Time.unscaledTime + UnityEngine.Random.Range(0.014f, 0.055f) / speed;

                    if (cellCursor >= totalCells)
                    {
                        curtains.row.style.display = DisplayStyle.None;
                        curtains.below.style.display = DisplayStyle.None;
                        if (_activeReveals.TryGetValue(container, out var s) && s != null)
                        {
                            s.Pause();
                            _activeReveals.Remove(container);
                        }

                        PlaySequentialRevealItems(container, items, isView: true, onComplete, speed);
                        return;
                    }

                    int r = cellCursor / cols;
                    int c = cellCursor % cols;
                    curtains.row.style.top = Length.Percent(r * rowHeightPct);
                    curtains.row.style.height = Length.Percent(rowHeightPct);
                    curtains.row.style.left = Length.Percent((float)c / cols * 100f);

                    if (r + 1 < rows)
                    {
                        curtains.below.style.display = DisplayStyle.Flex;
                        curtains.below.style.top = Length.Percent((r + 1) * rowHeightPct);
                    }
                    else
                    {
                        curtains.below.style.display = DisplayStyle.None;
                    }
                }).Every(0);

                _activeReveals[container] = schedule;
                return;
            }

            // Tooltips e hover tags: espera layout resolver, depois imprime linha por linha da esquerda para a direita
            container.style.visibility = Visibility.Hidden;
            curtains.row.style.display = DisplayStyle.None;
            curtains.below.style.display = DisplayStyle.None;

            bool layoutReady = false;
            float fullW = 0f;
            float fullH = 0f;
            bool singleLine = false;
            bool isBottomAnchored = false;
            int tipRows = 4;
            int tipCols = 6;
            int tipTotalCells = 6;
            int tipCursor = 0;
            float tipStartWait = Time.unscaledTime;
            float tipNextStep = 0f;

            var tipSchedule = container.schedule.Execute(() =>
            {
                if (!layoutReady)
                {
                    float rw = container.resolvedStyle.width;
                    float rh = container.resolvedStyle.height;
                    if ((rw <= 1f || rh <= 1f) && Time.unscaledTime - tipStartWait < 0.12f)
                        return;

                    fullW = rw > 1f ? rw : 120f;
                    fullH = rh > 1f ? rh : 24f;
                    singleLine = fullH <= 36f;
                    isBottomAnchored = container.ClassListContains("war-invest-tooltip") ||
                                       container.ClassListContains("election-convert-tooltip");
                    tipRows = singleLine ? 1 : 4;
                    tipCols = 6;
                    tipTotalCells = tipRows * tipCols;
                    layoutReady = true;

                    container.style.overflow = Overflow.Hidden;
                    container.style.visibility = Visibility.Visible;
                    if (singleLine)
                    {
                        container.style.maxWidth = Length.Pixels(0f);
                        container.style.maxHeight = StyleKeyword.Null;
                    }
                    else
                    {
                        float rowH = fullH / tipRows;
                        if (isBottomAnchored)
                        {
                            container.style.top = Length.Pixels(container.layout.y);
                            container.style.bottom = StyleKeyword.Auto;
                        }
                        container.style.maxWidth = StyleKeyword.Null;
                        container.style.maxHeight = Length.Pixels(rowH);
                        curtains.row.BringToFront();
                        curtains.row.style.borderLeftWidth = 2f;
                        curtains.row.style.borderLeftColor = new StyleColor(new Color(74f / 255f, 222f / 255f, 128f / 255f, 1f));
                        curtains.row.style.display = DisplayStyle.Flex;
                        curtains.row.style.top = Length.Pixels(0f);
                        curtains.row.style.height = Length.Pixels(rowH + 2f);
                        curtains.row.style.left = Length.Percent(0f);
                        curtains.row.style.right = -2f;
                    }
                    tipNextStep = Time.unscaledTime;
                    return;
                }

                if (Time.unscaledTime < tipNextStep) return;

                tipCursor = Mathf.Min(tipTotalCells, tipCursor + UnityEngine.Random.Range(1, 5));
                tipNextStep = Time.unscaledTime + UnityEngine.Random.Range(0.016f, 0.048f);

                if (tipCursor >= tipTotalCells)
                {
                    container.style.maxWidth = StyleKeyword.Null;
                    container.style.maxHeight = StyleKeyword.Null;
                    container.style.top = StyleKeyword.Null;
                    container.style.bottom = StyleKeyword.Null;
                    container.style.overflow = StyleKeyword.Null;
                    curtains.row.style.display = DisplayStyle.None;
                    curtains.below.style.display = DisplayStyle.None;
                    if (_activeReveals.TryGetValue(container, out var s) && s != null)
                    {
                        s.Pause();
                        _activeReveals.Remove(container);
                    }

                    PlaySequentialRevealItems(container, items, isView: false, onComplete, speed);
                    return;
                }

                if (singleLine)
                {
                    container.style.maxWidth = Length.Pixels(fullW * ((float)tipCursor / tipCols));
                }
                else
                {
                    int r = tipCursor / tipCols;
                    int c = tipCursor % tipCols;
                    float rowH = fullH / tipRows;
                    float visibleH = (r + 1) * rowH;
                    container.style.maxHeight = Length.Pixels(visibleH);
                    curtains.row.style.top = Length.Pixels(r * rowH);
                    curtains.row.style.height = Length.Pixels(rowH + 2f);
                    curtains.row.style.left = Length.Percent((float)c / tipCols * 100f);
                }
            }).Every(0);

            _activeReveals[container] = tipSchedule;
        }

        private void CancelRetroReveal(VisualElement container, bool restoreText = true)
        {
            if (container == null) return;

            if (_activeReveals.TryGetValue(container, out var revealSched) && revealSched != null)
            {
                revealSched.Pause();
                _activeReveals.Remove(container);
            }

            if (_activeContainerTypewriters.TryGetValue(container, out var twSched) && twSched != null)
            {
                twSched.Pause();
                _activeContainerTypewriters.Remove(container);
            }

            container.style.maxWidth = StyleKeyword.Null;
            container.style.maxHeight = StyleKeyword.Null;
            container.style.top = StyleKeyword.Null;
            container.style.bottom = StyleKeyword.Null;
            container.style.overflow = StyleKeyword.Null;
            container.style.visibility = StyleKeyword.Null;

            if (_scanCurtains.TryGetValue(container, out var curtains))
            {
                if (curtains.row != null) curtains.row.style.display = DisplayStyle.None;
                if (curtains.below != null) curtains.below.style.display = DisplayStyle.None;
            }

            if (_revealItems.TryGetValue(container, out var items) && items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item.TextEl != null)
                    {
                        var te = item.TextEl;
                        _typingTextElements.Remove(te);
                        te.style.visibility = StyleKeyword.Null;
                        if (restoreText && _originalTexts.TryGetValue(te, out var orig))
                        {
                            te.text = orig;
                        }
                    }
                    else if (item.FillEl != null)
                    {
                        item.FillEl.style.visibility = StyleKeyword.Null;
                        if (item.Kind == RevealItemKind.BarBottomUp)
                            item.FillEl.style.height = Length.Percent(item.TargetPercent);
                        else if (item.Kind == RevealItemKind.BarLeftToRight)
                            item.FillEl.style.width = Length.Percent(item.TargetPercent);
                    }
                }
                _revealItems.Remove(container);
            }
        }

        private void CancelHoverReveals()
        {
            CancelRetroReveal(tooltipInvestTech, restoreText: true);
            CancelRetroReveal(tooltipInvestTroops, restoreText: true);
            CancelRetroReveal(tooltipWarInfo, restoreText: true);
            CancelRetroReveal(tooltipElectionConvert, restoreText: true);
            CancelRetroReveal(tooltipElectionInfo, restoreText: true);
            CancelRetroReveal(hoverTagNature, restoreText: true);
            CancelRetroReveal(hoverTagEconomy, restoreText: true);
            CancelRetroReveal(hoverTagRelations, restoreText: true);
            CancelRetroReveal(hoverTagPeople, restoreText: true);
            CancelRetroReveal(hoverTagCorruption, restoreText: true);
        }

        private void CancelAllReveals()
        {
            var keys = new List<VisualElement>();
            foreach (var k in _activeReveals.Keys) keys.Add(k);
            foreach (var k in _activeContainerTypewriters.Keys)
            {
                if (!keys.Contains(k)) keys.Add(k);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                CancelRetroReveal(keys[i], restoreText: true);
            }
        }

        private string GetRevealFullText(TextElement te)
        {
            if (te == tooltipWarInfoText && !string.IsNullOrEmpty(warInfoRichText)) return warInfoRichText;
            if (te == tooltipElectionInfoText && !string.IsNullOrEmpty(electionInfoRichText)) return electionInfoRichText;
            if (_originalTexts.TryGetValue(te, out var stored) && !string.IsNullOrEmpty(stored)) return stored;
            return te.text ?? string.Empty;
        }

        private List<RevealItem> CollectRevealItems(VisualElement container, bool isView)
        {
            var results = new List<RevealItem>();
            if (container == null) return results;
            CollectRevealItemsRecursive(container, container, isView, results);
            return results;
        }

        private void CollectRevealItemsRecursive(VisualElement el, VisualElement stopAt, bool isView, List<RevealItem> results)
        {
            if (el == null) return;
            if (el.name == "retro-scan-curtain-row" || el.name == "retro-scan-curtain-below") return;
            if (el.ClassListContains("hidden") || el.style.display == DisplayStyle.None) return;

            if (isView && el != stopAt && IsSkippedBranchDuringViewReveal(el)) return;

            if (el is TextElement te)
            {
                if (!isView || !IsSkippedTextElementDuringViewReveal(te))
                {
                    string txt = GetRevealFullText(te);
                    int visibleCount = CountVisibleRichChars(txt);
                    if (visibleCount > 0)
                    {
                        results.Add(new RevealItem { Kind = RevealItemKind.Text, TextEl = te, Weight = visibleCount });
                    }
                }
            }
            else
            {
                if (GetRevealBarFillKindAndWeight(el, out var kind, out int fillWeight, out float targetPct))
                {
                    results.Add(new RevealItem
                    {
                        Kind = kind,
                        FillEl = el,
                        Weight = fillWeight,
                        TargetPercent = targetPct
                    });
                }
            }

            int childCount = el.childCount;
            for (int i = 0; i < childCount; i++)
            {
                CollectRevealItemsRecursive(el[i], stopAt, isView, results);
            }
        }

        private static bool IsSkippedBranchDuringViewReveal(VisualElement el)
        {
            return el.ClassListContains("stat-detail-view") ||
                   el.ClassListContains("info-tooltip") ||
                   el.ClassListContains("war-invest-tooltip") ||
                   el.ClassListContains("election-tooltip") ||
                   el.ClassListContains("election-convert-tooltip") ||
                   el.ClassListContains("gov-hover-tag") ||
                   el.ClassListContains("dead-overlay") ||
                   el.ClassListContains("attr-arrow") ||
                   el.ClassListContains("war-attr-arrow") ||
                   el.ClassListContains("ghost-fill") ||
                   el.ClassListContains("war-level-seg-preview") ||
                   el.ClassListContains("war-invest-preview") ||
                   el.ClassListContains("election-score-preview") ||
                   el.ClassListContains("tooltip-loss-preview");
        }

        private static bool IsSkippedTextElementDuringViewReveal(TextElement te)
        {
            return te.name == "war-invest-counter" ||
                   te.name == "election-funds-delta" ||
                   te.name.StartsWith("arrow-", StringComparison.Ordinal);
        }

        private static bool GetRevealBarFillKindAndWeight(VisualElement el, out RevealItemKind kind, out int weight, out float targetPct)
        {
            if (el.ClassListContains("card-bg-fill") || el.ClassListContains("corruption-bg-fill"))
            {
                kind = RevealItemKind.BarBottomUp;
                weight = 5;
                targetPct = el.style.height.keyword == StyleKeyword.Null ? 0f : el.style.height.value.value;
                return true;
            }
            if (el.ClassListContains("war-invest-fill"))
            {
                kind = RevealItemKind.BarBottomUp;
                weight = 3;
                targetPct = el.style.height.keyword == StyleKeyword.Null ? 100f : el.style.height.value.value;
                return true;
            }
            if (el.ClassListContains("war-pc-player-fill") ||
                el.ClassListContains("war-pc-enemy-fill") ||
                el.ClassListContains("election-score-fill"))
            {
                kind = RevealItemKind.BarLeftToRight;
                weight = 6;
                targetPct = el.style.width.keyword == StyleKeyword.Null ? 0f : el.style.width.value.value;
                return true;
            }
            if (el.ClassListContains("tooltip-mini-fill"))
            {
                kind = RevealItemKind.BarLeftToRight;
                weight = 4;
                targetPct = el.style.width.keyword == StyleKeyword.Null ? 0f : el.style.width.value.value;
                return true;
            }
            if (el.ClassListContains("war-pc-bar-divider"))
            {
                kind = RevealItemKind.BarSegment;
                weight = 1;
                targetPct = 100f;
                return true;
            }
            if (el.ClassListContains("war-level-seg-fill"))
            {
                float w = el.style.width.keyword == StyleKeyword.Null ? 0f : el.style.width.value.value;
                if (w > 0.1f)
                {
                    kind = RevealItemKind.BarSegment;
                    weight = 3;
                    targetPct = w;
                    return true;
                }
            }

            kind = RevealItemKind.BarSegment;
            weight = 0;
            targetPct = 0f;
            return false;
        }

        private void PlaySequentialRevealItems(VisualElement container, List<RevealItem> items, bool isView, Action onComplete = null, float speedMultiplier = 1f)
        {
            if (items == null || items.Count == 0)
            {
                CancelRetroReveal(container, restoreText: true);
                onComplete?.Invoke();
                return;
            }

            int totalWeight = 0;
            for (int i = 0; i < items.Count; i++)
            {
                totalWeight += items[i].Weight;
            }

            if (totalWeight <= 0)
            {
                CancelRetroReveal(container, restoreText: true);
                onComplete?.Invoke();
                return;
            }

            float speed = Mathf.Max(0.25f, speedMultiplier);
            int globalCursor = 0;
            float nextStepTime = Time.unscaledTime;
            int maxChunk = Mathf.Max(1, Mathf.RoundToInt((isView ? 6 : 4) * speed));

            var schedule = container.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextStepTime) return;

                globalCursor = Mathf.Min(totalWeight, globalCursor + UnityEngine.Random.Range(1, maxChunk + 1));
                nextStepTime = Time.unscaledTime + UnityEngine.Random.Range(0.018f, 0.065f) / speed;
                int remaining = globalCursor;

                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item.TextEl != null)
                    {
                        var te = item.TextEl;
                        string full = GetRevealFullText(te);
                        int len = item.Weight;

                        if (remaining >= len)
                        {
                            te.style.visibility = Visibility.Visible;
                            te.text = full;
                            remaining -= len;
                        }
                        else if (remaining > 0)
                        {
                            te.style.visibility = Visibility.Visible;
                            te.text = BuildFixedRichTypewriterText(full, remaining);
                            remaining = 0;
                        }
                        else
                        {
                            te.style.visibility = Visibility.Hidden;
                            te.text = BuildFixedRichTypewriterText(full, 0);
                        }
                    }
                    else if (item.FillEl != null)
                    {
                        if (remaining > 0)
                        {
                            int shown = Mathf.Min(item.Weight, remaining);
                            float frac = (float)shown / Mathf.Max(1, item.Weight);
                            item.FillEl.style.visibility = Visibility.Visible;
                            if (item.Kind == RevealItemKind.BarBottomUp)
                            {
                                item.FillEl.style.height = Length.Percent(item.TargetPercent * frac);
                            }
                            else if (item.Kind == RevealItemKind.BarLeftToRight)
                            {
                                item.FillEl.style.width = Length.Percent(item.TargetPercent * frac);
                            }
                            remaining -= shown;
                        }
                        else
                        {
                            item.FillEl.style.visibility = Visibility.Hidden;
                            if (item.Kind == RevealItemKind.BarBottomUp)
                            {
                                item.FillEl.style.height = Length.Percent(0f);
                            }
                            else if (item.Kind == RevealItemKind.BarLeftToRight)
                            {
                                item.FillEl.style.width = Length.Percent(0f);
                            }
                        }
                    }
                }

                if (globalCursor >= totalWeight)
                {
                    if (_activeContainerTypewriters.TryGetValue(container, out var s) && s != null)
                    {
                        s.Pause();
                        _activeContainerTypewriters.Remove(container);
                    }
                    for (int i = 0; i < items.Count; i++)
                    {
                        var item = items[i];
                        if (item.TextEl != null)
                        {
                            var te = item.TextEl;
                            _typingTextElements.Remove(te);
                            te.style.visibility = StyleKeyword.Null;
                            te.text = GetRevealFullText(te);
                        }
                        else if (item.FillEl != null)
                        {
                            item.FillEl.style.visibility = StyleKeyword.Null;
                            if (item.Kind == RevealItemKind.BarBottomUp)
                                item.FillEl.style.height = Length.Percent(item.TargetPercent);
                            else if (item.Kind == RevealItemKind.BarLeftToRight)
                                item.FillEl.style.width = Length.Percent(item.TargetPercent);
                        }
                    }
                    _revealItems.Remove(container);
                    if (isView) ApplyVisualValues();
                    onComplete?.Invoke();
                }
            }).Every(0);

            _activeContainerTypewriters[container] = schedule;
        }

        private static int CountVisibleRichChars(string richText)
        {
            int count = 0;
            bool inTag = false;
            for (int i = 0; i < richText.Length; i++)
            {
                char c = richText[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (!inTag) count++;
            }
            return count;
        }

        private static string BuildFixedRichTypewriterText(string richText, int visibleCount)
        {
            var sb = new System.Text.StringBuilder(richText.Length + 32);
            int shown = 0;
            bool inColor = false;
            bool hidStarted = false;

            for (int i = 0; i < richText.Length; i++)
            {
                if (richText[i] == '<')
                {
                    int close = richText.IndexOf('>', i);
                    if (close >= 0)
                    {
                        string tag = richText.Substring(i, close - i + 1);
                        bool isColorOpen = tag.StartsWith("<color", StringComparison.OrdinalIgnoreCase);
                        bool isColorClose = tag.Equals("</color>", StringComparison.OrdinalIgnoreCase);

                        if (!hidStarted)
                        {
                            if (isColorOpen) inColor = true;
                            else if (isColorClose) inColor = false;
                            sb.Append(tag);
                        }
                        else if (!isColorOpen && !isColorClose)
                        {
                            sb.Append(tag);
                        }

                        i = close;
                        continue;
                    }
                }

                if (!hidStarted && shown >= visibleCount)
                {
                    if (inColor) sb.Append("</color>");
                    sb.Append("<color=#00000000>");
                    hidStarted = true;
                }

                sb.Append(richText[i]);
                if (!hidStarted) shown++;
            }

            if (hidStarted) sb.Append("</color>");
            return sb.ToString();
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
        /// Atualiza imediatamente os preenchimentos e números sem interpolação suave (estilo retrô instantâneo).
        /// </summary>
        public void AnimateStatsInterpolation(
            float targetClimate,
            float targetEconomy,
            float targetRelations,
            float targetPeople,
            float targetCorruption,
            float duration = -1f)
        {
            StopStatsInterpolation();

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
