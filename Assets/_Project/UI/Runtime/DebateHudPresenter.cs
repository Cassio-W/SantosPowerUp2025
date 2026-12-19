using System;
using System.Collections;
using System.Collections.Generic;
using Mandato.Core;
using Mandato.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Presenter da HUD de tela (screen-space UI Toolkit) do minigame de Debate Presidencial (Mês 6 / Junho 2029).
    /// Recebe projeções somente-leitura (sessão + probabilidades reveladas) e dispara intenções
    /// (OnActionSelected / OnExitRequested) sem executar regras de gameplay.
    /// </summary>
    public class DebateHudPresenter : MonoBehaviour
    {
        [Header("UI Document & Assets")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset uxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        public event Action<DebateAction> OnActionSelected;
        public event Action OnExitRequested;

        private VisualElement root;
        private Button btnAttack, btnDefend, btnManipulate;
        private readonly List<Label> md3Pips = new List<Label>();

        private VisualElement summaryOverlay;
        private Label summaryTitle;
        private Label summaryScore;
        private Label summaryBody;
        private Button btnContinue;

        // Embate central (Jogador vs NPC) e brilho na tela
        private VisualElement screenFlash;
        private VisualElement clashOverlay;
        private VisualElement clashPlayerBadge, clashRivalBadge;
        private VisualElement clashPlayerIcon, clashRivalIcon;
        private Coroutine clashCoroutine;
        private DebateAction clashPlayerAction, clashRivalAction;
        private Color? clashPlayerColorOverride, clashRivalColorOverride;

        // Faixa azul de início de round (MD5) e divisória de tela dividida
        private VisualElement splitDivider;
        private VisualElement roundBanner;
        private Label roundBannerTitle;
        private Label roundBannerPlayerName, roundBannerRivalName;
        private Label roundBannerPlayerScore, roundBannerRivalScore;
        private Coroutine roundBannerCoroutine;

        // Roda de ações (3 setores iguais, divisão em Y) e faixa jornalística
        private VisualElement wheel;
        private VisualElement wheelCanvas;
        private VisualElement iconAttack, iconDefend, iconManipulate;
        private VisualElement hoverTooltip;
        private VisualElement tooltipIconAttack, tooltipIconDefend, tooltipIconManipulate;
        private VisualElement tooltipResultAttack, tooltipResultDefend, tooltipResultManipulate;
        private VisualElement tickerViewport;
        private Label tickerText;
        private IVisualElementScheduledItem tickerSchedule;
        private float tickerOffset;
        private int hoveredSector = -1; // 0 = Atacar, 1 = Defender, 2 = Manipular
        private const float TickerSpeedPxPerSec = 110f;

        private bool isInputEnabled = false;
        private bool isSummaryVisible = false;
        private bool isInitialized = false;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
        }

        private void OnDisable()
        {
            if (clashCoroutine != null)
            {
                StopCoroutine(clashCoroutine);
                clashCoroutine = null;
            }
            if (roundBannerCoroutine != null)
            {
                StopCoroutine(roundBannerCoroutine);
                roundBannerCoroutine = null;
            }
            ResetClashVisuals();
            ResetRoundBannerVisuals();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (GamePauseState.IsPaused) return;

            if (isSummaryVisible)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                {
                    OnContinueClicked();
                }
                return;
            }

            if (!isInputEnabled) return;

            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                TriggerAction(DebateAction.Attack);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            {
                TriggerAction(DebateAction.Defend);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            {
                TriggerAction(DebateAction.Manipulate);
            }
        }

        public bool EnsureInitialized()
        {
            if (isInitialized && root != null) return true;

            if (uiDocument == null)
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInChildren<UIDocument>();

            if (uiDocument == null) return false;

            if (uiDocument.panelSettings == null && panelSettings != null)
                uiDocument.panelSettings = panelSettings;

            if (uiDocument.visualTreeAsset == null)
            {
                if (uxmlAsset != null)
                {
                    uiDocument.visualTreeAsset = uxmlAsset;
                }
#if UNITY_EDITOR
                else
                {
                    var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Debate/DebateHud.uxml");
                    if (loaded != null) uiDocument.visualTreeAsset = loaded;
                }
#endif
            }

            root = uiDocument.rootVisualElement;
            if (root == null) return false;

            md3Pips.Clear();
            for (int i = 0; i < 5; i++)
            {
                var pip = root.Q<Label>($"md3-pip-{i}");
                if (pip != null) md3Pips.Add(pip);
            }

            btnAttack = root.Q<Button>("btn-debate-attack");
            btnDefend = root.Q<Button>("btn-debate-defend");
            btnManipulate = root.Q<Button>("btn-debate-manipulate");

            if (btnAttack != null)
            {
                btnAttack.clicked -= OnAttackClicked;
                btnAttack.clicked += OnAttackClicked;
            }
            if (btnDefend != null)
            {
                btnDefend.clicked -= OnDefendClicked;
                btnDefend.clicked += OnDefendClicked;
            }
            if (btnManipulate != null)
            {
                btnManipulate.clicked -= OnManipulateClicked;
                btnManipulate.clicked += OnManipulateClicked;
            }

            wheel = root.Q<VisualElement>("debate-actions-wheel");
            wheelCanvas = root.Q<VisualElement>("debate-wheel-canvas");
            if (wheelCanvas != null)
            {
                wheelCanvas.generateVisualContent -= DrawWheel;
                wheelCanvas.generateVisualContent += DrawWheel;
            }
            if (wheel != null)
            {
                wheel.UnregisterCallback<PointerMoveEvent>(OnWheelPointerMove);
                wheel.RegisterCallback<PointerMoveEvent>(OnWheelPointerMove);
                wheel.UnregisterCallback<PointerLeaveEvent>(OnWheelPointerLeave);
                wheel.RegisterCallback<PointerLeaveEvent>(OnWheelPointerLeave);
                wheel.UnregisterCallback<PointerDownEvent>(OnWheelPointerDown);
                wheel.RegisterCallback<PointerDownEvent>(OnWheelPointerDown);
            }

            iconAttack = root.Q<VisualElement>("icon-debate-attack");
            iconDefend = root.Q<VisualElement>("icon-debate-defend");
            iconManipulate = root.Q<VisualElement>("icon-debate-manipulate");

            hoverTooltip = root.Q<VisualElement>("debate-hover-tooltip");
            tooltipIconAttack = root.Q<VisualElement>("tooltip-icon-attack");
            tooltipIconDefend = root.Q<VisualElement>("tooltip-icon-defend");
            tooltipIconManipulate = root.Q<VisualElement>("tooltip-icon-manipulate");
            tooltipResultAttack = root.Q<VisualElement>("tooltip-result-attack");
            tooltipResultDefend = root.Q<VisualElement>("tooltip-result-defend");
            tooltipResultManipulate = root.Q<VisualElement>("tooltip-result-manipulate");

            RegisterVisualContent(iconAttack, DrawAttackIcon);
            RegisterVisualContent(tooltipIconAttack, DrawAttackIcon);
            RegisterVisualContent(iconDefend, DrawDefendIcon);
            RegisterVisualContent(tooltipIconDefend, DrawDefendIcon);
            RegisterVisualContent(iconManipulate, DrawManipulateIcon);
            RegisterVisualContent(tooltipIconManipulate, DrawManipulateIcon);

            RegisterVisualContent(tooltipResultAttack, DrawTooltipResultAttack);
            RegisterVisualContent(tooltipResultDefend, DrawTooltipResultDefend);
            RegisterVisualContent(tooltipResultManipulate, DrawTooltipResultManipulate);

            UpdateHoverTooltip();

            tickerViewport = root.Q<VisualElement>("debate-ticker-viewport");
            tickerText = root.Q<Label>("debate-ticker-text");
            tickerSchedule?.Pause();
            if (tickerViewport != null && tickerText != null)
            {
                tickerOffset = tickerViewport.resolvedStyle.width > 0 ? tickerViewport.resolvedStyle.width : 1920f;
                tickerSchedule = tickerText.schedule.Execute(TickTicker).Every(16);
            }

            summaryOverlay = root.Q<VisualElement>("debate-summary-overlay");
            summaryTitle = root.Q<Label>("debate-summary-title");
            summaryScore = root.Q<Label>("debate-summary-score");
            summaryBody = root.Q<Label>("debate-summary-body");
            btnContinue = root.Q<Button>("btn-debate-continue");
            if (btnContinue != null)
            {
                btnContinue.clicked -= OnContinueClicked;
                btnContinue.clicked += OnContinueClicked;
            }

            screenFlash = root.Q<VisualElement>("debate-screen-flash");
            clashOverlay = root.Q<VisualElement>("debate-clash-overlay");
            clashPlayerBadge = root.Q<VisualElement>("debate-clash-player");
            clashRivalBadge = root.Q<VisualElement>("debate-clash-rival");
            clashPlayerIcon = root.Q<VisualElement>("debate-clash-player-icon");
            clashRivalIcon = root.Q<VisualElement>("debate-clash-rival-icon");
            RegisterVisualContent(clashPlayerIcon, DrawClashPlayerIcon);
            RegisterVisualContent(clashRivalIcon, DrawClashRivalIcon);

            splitDivider = root.Q<VisualElement>("debate-split-divider");
            roundBanner = root.Q<VisualElement>("debate-round-banner");
            roundBannerTitle = root.Q<Label>("round-banner-title");
            roundBannerPlayerName = root.Q<Label>("round-banner-player-name");
            roundBannerRivalName = root.Q<Label>("round-banner-rival-name");
            roundBannerPlayerScore = root.Q<Label>("round-banner-player-score");
            roundBannerRivalScore = root.Q<Label>("round-banner-rival-score");

            isInitialized = true;
            return true;
        }

        public void SetHeader(string rivalDisplayName, int rivalRelation)
        {
            // Nome do candidato e placar agora são exibidos nas telas CRT verticais dos palanques.
        }

        public void RenderState(DebateSession session, RevealedProbabilities revealed)
        {
            EnsureInitialized();
            if (session == null) return;

            // Atualiza pips das 5 MD3
            var completed = session.GetMd3CompletedCopy();
            var results = session.GetMd3ResultsCopy();
            for (int i = 0; i < md3Pips.Count; i++)
            {
                var pip = md3Pips[i];
                pip.RemoveFromClassList("pip-pending");
                pip.RemoveFromClassList("pip-active");
                pip.RemoveFromClassList("pip-won");
                pip.RemoveFromClassList("pip-lost");

                if (i < completed.Length && completed[i])
                {
                    pip.AddToClassList(results[i] ? "pip-won" : "pip-lost");
                }
                else if (!session.IsFinished && i == session.CurrentMd3Index)
                {
                    pip.AddToClassList("pip-active");
                }
                else
                {
                    pip.AddToClassList("pip-pending");
                }
            }

            RenderProbabilities(revealed);
        }

        public void RenderProbabilities(RevealedProbabilities revealed)
        {
            // Painel de leitura tática removido da HUD.
        }

        public void ShowDuelFeedback(DebateDuelReport report, string rivalLine)
        {
            // Caixa de feedback do duelo removida da HUD.
        }

        public void SetActionsInteractable(bool interactable)
        {
            isInputEnabled = interactable;
            btnAttack?.SetEnabled(interactable);
            btnDefend?.SetEnabled(interactable);
            btnManipulate?.SetEnabled(interactable);
            if (!interactable)
            {
                hoveredSector = -1;
                UpdateHoverTooltip();
            }
            wheelCanvas?.MarkDirtyRepaint();
        }

        // ─── Faixa jornalística rolante ───────────────────────────────────────

        private void TickTicker()
        {
            float viewportW = tickerViewport.resolvedStyle.width;
            float textW = tickerText.resolvedStyle.width;
            if (float.IsNaN(viewportW) || float.IsNaN(textW) || viewportW <= 0f || textW <= 0f) return;

            tickerOffset -= TickerSpeedPxPerSec * 0.016f;
            if (tickerOffset < -textW) tickerOffset = viewportW;
            tickerText.style.left = tickerOffset;
        }

        // ─── Roda de ações (3 setores de 120°, divisórias em Y) ───────────────
        // Setores (ângulos de tela, horário, 0° = direita):
        //   0 Atacar:    210° → 330° (topo)
        //   1 Defender:  330° →  90° (inferior direito)
        //   2 Manipular:  90° → 210° (inferior esquerdo)

        private static readonly float[] WheelStartAngles = { 210f, 330f, 90f };

        private void DrawWheel(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float w = wheelCanvas.resolvedStyle.width > 0 ? wheelCanvas.resolvedStyle.width : 340f;
            float h = wheelCanvas.resolvedStyle.height > 0 ? wheelCanvas.resolvedStyle.height : 340f;
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            float R = Mathf.Min(c.x, c.y) - 3f;

            Color[] accents =
            {
                new Color(0.73f, 0.11f, 0.11f), // atacar
                new Color(0.39f, 0.45f, 0.55f), // defender
                new Color(0.71f, 0.33f, 0.04f)  // manipular
            };

            for (int i = 0; i < 3; i++)
            {
                bool hovered = isInputEnabled && hoveredSector == i;
                Color baseCol = new Color(0.15f, 0.17f, 0.20f, 0.95f);
                Color fill = hovered ? Color.Lerp(baseCol, accents[i], 0.55f) : Color.Lerp(baseCol, accents[i], 0.15f);
                if (!isInputEnabled) fill.a = 0.6f;

                p.BeginPath();
                p.MoveTo(c);
                p.Arc(c, R, Angle.Degrees(WheelStartAngles[i]), Angle.Degrees(WheelStartAngles[i] + 120f), ArcDirection.Clockwise);
                p.ClosePath();
                p.fillColor = fill;
                p.Fill();
            }

            // Divisórias em Y (270° sobe-esq/dir: 210°, 330° e 90°)
            p.strokeColor = new Color(0.82f, 0.84f, 0.88f, 0.8f);
            p.lineWidth = 2f;
            foreach (float a in WheelStartAngles)
            {
                float r = a * Mathf.Deg2Rad;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * R);
                p.Stroke();
            }

            p.BeginPath();
            p.Arc(c, R, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
            p.strokeColor = new Color(0.82f, 0.84f, 0.88f, 0.95f);
            p.lineWidth = 3f;
            p.Stroke();
        }

        private int GetSectorFromLocalPos(Vector2 pos)
        {
            if (wheel == null) return -1;
            float w = wheel.resolvedStyle.width > 0 ? wheel.resolvedStyle.width : 340f;
            float h = wheel.resolvedStyle.height > 0 ? wheel.resolvedStyle.height : 340f;
            Vector2 off = pos - new Vector2(w * 0.5f, h * 0.5f);
            float dist = off.magnitude;
            if (dist < 4f || dist > w * 0.5f) return -1;

            float ang = Mathf.Atan2(off.y, off.x) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            if (ang >= 210f && ang < 330f) return 0;
            if (ang >= 90f && ang < 210f) return 2;
            return 1;
        }

        private void OnWheelPointerMove(PointerMoveEvent evt)
        {
            int sector = isInputEnabled ? GetSectorFromLocalPos(evt.localPosition) : -1;
            if (sector == hoveredSector) return;
            hoveredSector = sector;
            UpdateHoverTooltip();
            wheelCanvas?.MarkDirtyRepaint();
        }

        private void OnWheelPointerLeave(PointerLeaveEvent evt)
        {
            if (hoveredSector == -1) return;
            hoveredSector = -1;
            UpdateHoverTooltip();
            wheelCanvas?.MarkDirtyRepaint();
        }

        private void OnWheelPointerDown(PointerDownEvent evt)
        {
            int sector = GetSectorFromLocalPos(evt.localPosition);
            if (sector == 0) TriggerAction(DebateAction.Attack);
            else if (sector == 1) TriggerAction(DebateAction.Defend);
            else if (sector == 2) TriggerAction(DebateAction.Manipulate);
        }

        // ─── Ícones Placeholder e Balão de Matchups no Hover ──────────────────

        private static void RegisterVisualContent(VisualElement el, Action<MeshGenerationContext> drawer)
        {
            if (el == null) return;
            el.generateVisualContent -= drawer;
            el.generateVisualContent += drawer;
        }

        private void UpdateHoverTooltip()
        {
            if (hoverTooltip == null) return;

            if (!isInputEnabled || hoveredSector < 0 || hoveredSector > 2)
            {
                hoverTooltip.AddToClassList("hidden");
                return;
            }

            hoverTooltip.RemoveFromClassList("hidden");
            tooltipResultAttack?.MarkDirtyRepaint();
            tooltipResultDefend?.MarkDirtyRepaint();
            tooltipResultManipulate?.MarkDirtyRepaint();
        }

        private static (float w, float h) GetElementSize(VisualElement el, float fallback)
        {
            float w = el != null && !float.IsNaN(el.resolvedStyle.width) && el.resolvedStyle.width > 0f ? el.resolvedStyle.width : fallback;
            float h = el != null && !float.IsNaN(el.resolvedStyle.height) && el.resolvedStyle.height > 0f ? el.resolvedStyle.height : fallback;
            return (w, h);
        }

        private void DrawClashPlayerIcon(MeshGenerationContext ctx) => DrawActionIcon(ctx, clashPlayerAction, clashPlayerColorOverride);
        private void DrawClashRivalIcon(MeshGenerationContext ctx) => DrawActionIcon(ctx, clashRivalAction, clashRivalColorOverride);

        private static void DrawActionIcon(MeshGenerationContext ctx, DebateAction action, Color? colorOverride)
        {
            switch (action)
            {
                case DebateAction.Attack: DrawAttackIcon(ctx, colorOverride); break;
                case DebateAction.Defend: DrawDefendIcon(ctx, colorOverride); break;
                case DebateAction.Manipulate: DrawManipulateIcon(ctx, colorOverride); break;
            }
        }

        private static void DrawAttackIcon(MeshGenerationContext ctx) => DrawAttackIcon(ctx, null);

        private static void DrawAttackIcon(MeshGenerationContext ctx, Color? colorOverride)
        {
            var (w, h) = GetElementSize(ctx.visualElement, 28f);
            var p = ctx.painter2D;
            p.strokeColor = colorOverride ?? new Color(0.988f, 0.647f, 0.647f, 1f); // #fca5a5
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // Lâmina diagonal (baixo-esquerda -> cima-direita)
            p.lineWidth = Mathf.Max(2f, w * 0.12f);
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.24f, h * 0.76f));
            p.LineTo(new Vector2(w * 0.80f, h * 0.20f));
            p.Stroke();

            // Ponta triangular sutil na extremidade da lâmina
            p.lineWidth = Mathf.Max(1.6f, w * 0.08f);
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.64f, h * 0.20f));
            p.LineTo(new Vector2(w * 0.80f, h * 0.20f));
            p.LineTo(new Vector2(w * 0.80f, h * 0.36f));
            p.Stroke();

            // Guarda cruzada
            p.lineWidth = Mathf.Max(2f, w * 0.11f);
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.22f, h * 0.56f));
            p.LineTo(new Vector2(w * 0.44f, h * 0.78f));
            p.Stroke();

            // Punho
            p.lineWidth = Mathf.Max(2f, w * 0.10f);
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.16f, h * 0.84f));
            p.LineTo(new Vector2(w * 0.31f, h * 0.69f));
            p.Stroke();
        }

        private static void DrawDefendIcon(MeshGenerationContext ctx) => DrawDefendIcon(ctx, null);

        private static void DrawDefendIcon(MeshGenerationContext ctx, Color? colorOverride)
        {
            var (w, h) = GetElementSize(ctx.visualElement, 28f);
            var p = ctx.painter2D;
            var stroke = colorOverride ?? new Color(0.796f, 0.835f, 0.882f, 1f); // #cbd5e1

            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.20f, h * 0.18f));
            p.LineTo(new Vector2(w * 0.80f, h * 0.18f));
            p.LineTo(new Vector2(w * 0.76f, h * 0.54f));
            p.LineTo(new Vector2(w * 0.50f, h * 0.84f));
            p.LineTo(new Vector2(w * 0.24f, h * 0.54f));
            p.ClosePath();

            p.fillColor = new Color(stroke.r, stroke.g, stroke.b, 0.18f);
            p.Fill();

            p.strokeColor = stroke;
            p.lineWidth = Mathf.Max(1.8f, w * 0.09f);
            p.lineJoin = LineJoin.Round;
            p.Stroke();
        }

        private static void DrawManipulateIcon(MeshGenerationContext ctx) => DrawManipulateIcon(ctx, null);

        private static void DrawManipulateIcon(MeshGenerationContext ctx, Color? colorOverride)
        {
            var (w, h) = GetElementSize(ctx.visualElement, 28f);
            var p = ctx.painter2D;
            var amber = colorOverride ?? new Color(0.988f, 0.827f, 0.302f, 1f); // #fcd34d

            p.strokeColor = amber;
            p.lineWidth = Mathf.Max(1.8f, w * 0.09f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // Contorno de olho estilizado (amêndoa superior + inferior)
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.12f, h * 0.50f));
            p.QuadraticCurveTo(new Vector2(w * 0.50f, h * 0.16f), new Vector2(w * 0.88f, h * 0.50f));
            p.QuadraticCurveTo(new Vector2(w * 0.50f, h * 0.84f), new Vector2(w * 0.12f, h * 0.50f));
            p.ClosePath();
            p.Stroke();

            // Íris central
            p.BeginPath();
            p.Arc(new Vector2(w * 0.50f, h * 0.50f), w * 0.15f, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
            p.fillColor = amber;
            p.Fill();
        }

        private void DrawTooltipResultAttack(MeshGenerationContext ctx) => DrawTooltipResultFor(ctx, DebateAction.Attack);
        private void DrawTooltipResultDefend(MeshGenerationContext ctx) => DrawTooltipResultFor(ctx, DebateAction.Defend);
        private void DrawTooltipResultManipulate(MeshGenerationContext ctx) => DrawTooltipResultFor(ctx, DebateAction.Manipulate);

        private void DrawTooltipResultFor(MeshGenerationContext ctx, DebateAction opponentAction)
        {
            if (hoveredSector < 0 || hoveredSector > 2) return;

            var (w, h) = GetElementSize(ctx.visualElement, 22f);
            var p = ctx.painter2D;
            DebateDuelOutcome outcome = DebateRules.ResolveDuel((DebateAction)hoveredSector, opponentAction);

            if (outcome == DebateDuelOutcome.PlayerWin)
            {
                // Check verde (#4ade80)
                p.strokeColor = new Color(0.290f, 0.871f, 0.502f, 1f);
                p.lineWidth = 3f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.18f, h * 0.54f));
                p.LineTo(new Vector2(w * 0.42f, h * 0.78f));
                p.LineTo(new Vector2(w * 0.84f, h * 0.24f));
                p.Stroke();
            }
            else if (outcome == DebateDuelOutcome.RivalWin)
            {
                // X vermelho (#f87171)
                p.strokeColor = new Color(0.973f, 0.443f, 0.443f, 1f);
                p.lineWidth = 3f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.22f, h * 0.22f));
                p.LineTo(new Vector2(w * 0.78f, h * 0.78f));
                p.MoveTo(new Vector2(w * 0.78f, h * 0.22f));
                p.LineTo(new Vector2(w * 0.22f, h * 0.78f));
                p.Stroke();
            }
            else
            {
                // Círculo branco vazado (#ffffff)
                p.strokeColor = Color.white;
                p.lineWidth = 2.6f;
                p.BeginPath();
                p.Arc(new Vector2(w * 0.50f, h * 0.50f), Mathf.Min(w, h) * 0.30f, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                p.Stroke();
            }
        }

        /// <summary>
        /// Executa a animação central de embate entre a escolha do jogador (esquerda) e do NPC (direita),
        /// disparando <paramref name="onImpact"/> na hora da batida e <paramref name="onFinished"/> ao final.
        /// </summary>
        public void PlayDuelClash(DebateDuelReport report, Action onImpact, Action onFinished)
        {
            EnsureInitialized();

            if (clashCoroutine != null)
            {
                StopCoroutine(clashCoroutine);
                clashCoroutine = null;
            }

            if (report == null || clashOverlay == null || !gameObject.activeInHierarchy)
            {
                ResetClashVisuals();
                onImpact?.Invoke();
                onFinished?.Invoke();
                return;
            }

            clashCoroutine = StartCoroutine(PlayDuelClashRoutine(report, onImpact, onFinished));
        }

        private IEnumerator PlayDuelClashRoutine(DebateDuelReport report, Action onImpact, Action onFinished)
        {
            clashPlayerAction = report.playerAction;
            clashRivalAction = report.rivalAction;
            clashPlayerColorOverride = null;
            clashRivalColorOverride = null;

            ResetClashBadgeStyle(clashPlayerBadge);
            ResetClashBadgeStyle(clashRivalBadge);
            clashOverlay.RemoveFromClassList("hidden");
            if (screenFlash != null)
            {
                screenFlash.RemoveFromClassList("hidden");
                screenFlash.style.opacity = 0f;
            }

            clashPlayerIcon?.MarkDirtyRepaint();
            clashRivalIcon?.MarkDirtyRepaint();

            // 1) Entrada lateral com fade-in (cada um do seu lado)
            float enterDur = 0.38f;
            float elapsed = 0f;
            while (elapsed < enterDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = EaseOutCubic(Mathf.Clamp01(elapsed / enterDur));
                SetClashBadgePose(clashPlayerBadge, Mathf.Lerp(-260f, -110f, u), 0f, u);
                SetClashBadgePose(clashRivalBadge, Mathf.Lerp(260f, 110f, u), 0f, u);
                yield return null;
            }
            SetClashBadgePose(clashPlayerBadge, -110f, 0f, 1f);
            SetClashBadgePose(clashRivalBadge, 110f, 0f, 1f);

            yield return new WaitForSecondsRealtime(0.14f);

            // 2) Batida rápida no centro
            float hitDur = 0.11f;
            elapsed = 0f;
            while (elapsed < hitDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / hitDur);
                float q = u * u;
                SetClashBadgePose(clashPlayerBadge, Mathf.Lerp(-110f, -42f, q), 0f, 1f);
                SetClashBadgePose(clashRivalBadge, Mathf.Lerp(110f, 42f, q), 0f, 1f);
                yield return null;
            }

            // Momento exato do impacto: flash na tela + áudio/luz/placar
            if (screenFlash != null)
            {
                Color flashCol = report.duelOutcome switch
                {
                    DebateDuelOutcome.PlayerWin => new Color(0.290f, 0.871f, 0.502f, 0.30f),
                    DebateDuelOutcome.RivalWin => new Color(0.973f, 0.443f, 0.443f, 0.30f),
                    _ => new Color(1f, 1f, 1f, 0.28f)
                };
                screenFlash.style.backgroundColor = flashCol;
                screenFlash.style.opacity = 1f;
            }
            onImpact?.Invoke();

            // Volta rápida para a posição de duelo
            float bounceDur = 0.16f;
            elapsed = 0f;
            while (elapsed < bounceDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = EaseOutCubic(Mathf.Clamp01(elapsed / bounceDur));
                SetClashBadgePose(clashPlayerBadge, Mathf.Lerp(-42f, -110f, u), 0f, 1f);
                SetClashBadgePose(clashRivalBadge, Mathf.Lerp(42f, 110f, u), 0f, 1f);
                if (screenFlash != null) screenFlash.style.opacity = Mathf.Lerp(1f, 0.72f, u);
                yield return null;
            }
            SetClashBadgePose(clashPlayerBadge, -110f, 0f, 1f);
            SetClashBadgePose(clashRivalBadge, 110f, 0f, 1f);

            // 3) Feedback do resultado
            Color neutralBorder = new Color(0.796f, 0.835f, 0.882f, 1f);
            Color neutralBg = new Color(20f / 255f, 23f / 255f, 28f / 255f, 0.92f);
            Color winGreen = new Color(0.290f, 0.871f, 0.502f, 1f);   // #4ade80
            Color loseRed = new Color(0.973f, 0.443f, 0.443f, 1f);    // #f87171

            if (report.duelOutcome == DebateDuelOutcome.Tie)
            {
                // Empate: brilho branco suave + saída simétrica para fora
                float glowDur = 0.55f;
                elapsed = 0f;
                while (elapsed < glowDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / glowDur);
                    float pulse = Mathf.Sin(t * Mathf.PI);

                    Color wCol = Color.white;
                    Color bg = Color.Lerp(neutralBg, new Color(1f, 1f, 1f, 0.32f), pulse);
                    Color bd = Color.Lerp(neutralBorder, wCol, pulse);
                    ApplyBadgeColors(clashPlayerBadge, bg, bd);
                    ApplyBadgeColors(clashRivalBadge, bg, bd);
                    clashPlayerColorOverride = Color.Lerp(GetBaseActionColor(clashPlayerAction), wCol, pulse);
                    clashRivalColorOverride = Color.Lerp(GetBaseActionColor(clashRivalAction), wCol, pulse);
                    clashPlayerIcon?.MarkDirtyRepaint();
                    clashRivalIcon?.MarkDirtyRepaint();

                    if (screenFlash != null) screenFlash.style.opacity = Mathf.Lerp(0.72f, 0f, t);
                    yield return null;
                }

                float exitDur = 0.38f;
                elapsed = 0f;
                while (elapsed < exitDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / exitDur);
                    float eased = u * u * u;
                    float alpha = 1f - eased;
                    SetClashBadgePose(clashPlayerBadge, Mathf.Lerp(-110f, -260f, eased), 0f, alpha);
                    SetClashBadgePose(clashRivalBadge, Mathf.Lerp(110f, 260f, eased), 0f, alpha);
                    yield return null;
                }
            }
            else
            {
                bool playerWon = report.duelOutcome == DebateDuelOutcome.PlayerWin;
                VisualElement winBadge = playerWon ? clashPlayerBadge : clashRivalBadge;
                VisualElement loseBadge = playerWon ? clashRivalBadge : clashPlayerBadge;
                float winX = playerWon ? -110f : 110f;
                float loseX = playerWon ? 110f : -110f;

                float feedbackDur = 0.85f;
                float moveDur = 0.45f;
                elapsed = 0f;
                while (elapsed < feedbackDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / feedbackDur);
                    float moveU = EaseOutCubic(Mathf.Clamp01(elapsed / moveDur));

                    float winY = Mathf.Lerp(0f, -34f, moveU);
                    float loseY = Mathf.Lerp(0f, 34f, moveU);
                    SetClashBadgePose(winBadge, winX, winY, 1f);
                    SetClashBadgePose(loseBadge, loseX, loseY, 1f);

                    bool blinkOn = (Mathf.FloorToInt(elapsed / 0.14f) % 2) == 0;
                    if (blinkOn)
                    {
                        ApplyBadgeColors(winBadge, new Color(0.08f, 0.33f, 0.18f, 0.94f), winGreen);
                        ApplyBadgeColors(loseBadge, new Color(0.45f, 0.10f, 0.10f, 0.94f), loseRed);
                        if (playerWon)
                        {
                            clashPlayerColorOverride = winGreen;
                            clashRivalColorOverride = loseRed;
                        }
                        else
                        {
                            clashPlayerColorOverride = loseRed;
                            clashRivalColorOverride = winGreen;
                        }
                    }
                    else
                    {
                        ApplyBadgeColors(winBadge, neutralBg, neutralBorder);
                        ApplyBadgeColors(loseBadge, neutralBg, neutralBorder);
                        clashPlayerColorOverride = null;
                        clashRivalColorOverride = null;
                    }
                    clashPlayerIcon?.MarkDirtyRepaint();
                    clashRivalIcon?.MarkDirtyRepaint();

                    if (screenFlash != null) screenFlash.style.opacity = Mathf.Lerp(0.72f, 0f, t);
                    yield return null;
                }

                float fadeDur = 0.25f;
                elapsed = 0f;
                while (elapsed < fadeDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / fadeDur);
                    float alpha = 1f - (u * u);
                    SetClashBadgePose(winBadge, winX, -34f, alpha);
                    SetClashBadgePose(loseBadge, loseX, 34f, alpha);
                    yield return null;
                }
            }

            ResetClashVisuals();
            clashCoroutine = null;
            onFinished?.Invoke();
        }

        private void ResetClashVisuals()
        {
            clashPlayerColorOverride = null;
            clashRivalColorOverride = null;
            if (clashOverlay != null) clashOverlay.AddToClassList("hidden");
            if (screenFlash != null)
            {
                screenFlash.AddToClassList("hidden");
                screenFlash.style.opacity = 0f;
                screenFlash.style.backgroundColor = StyleKeyword.Null;
            }
            ResetClashBadgeStyle(clashPlayerBadge);
            ResetClashBadgeStyle(clashRivalBadge);
        }

        private static void ResetClashBadgeStyle(VisualElement badge)
        {
            if (badge == null) return;
            badge.style.translate = StyleKeyword.Null;
            badge.style.opacity = 1f;
            badge.style.backgroundColor = StyleKeyword.Null;
            badge.style.borderTopColor = StyleKeyword.Null;
            badge.style.borderRightColor = StyleKeyword.Null;
            badge.style.borderBottomColor = StyleKeyword.Null;
            badge.style.borderLeftColor = StyleKeyword.Null;
        }

        private static void SetClashBadgePose(VisualElement badge, float x, float y, float opacity)
        {
            if (badge == null) return;
            badge.style.translate = new StyleTranslate(new Translate(x, y));
            badge.style.opacity = opacity;
        }

        private static void ApplyBadgeColors(VisualElement badge, Color bg, Color border)
        {
            if (badge == null) return;
            badge.style.backgroundColor = bg;
            badge.style.borderTopColor = border;
            badge.style.borderRightColor = border;
            badge.style.borderBottomColor = border;
            badge.style.borderLeftColor = border;
        }

        private static Color GetBaseActionColor(DebateAction action) => action switch
        {
            DebateAction.Attack => new Color(0.988f, 0.647f, 0.647f, 1f),
            DebateAction.Defend => new Color(0.796f, 0.835f, 0.882f, 1f),
            _ => new Color(0.988f, 0.827f, 0.302f, 1f)
        };

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        /// <summary>
        /// Exibe a faixa azul de início de round (MD5) na parte inferior da tela (direita -> esquerda),
        /// recolhendo a roda de ações para baixo caso não seja o primeiro round e reexibindo-a ao final.
        /// </summary>
        public void PlayRoundBanner(
            int roundNumber,
            int totalRounds,
            string playerName,
            int playerMd5Score,
            string rivalName,
            int rivalMd5Score,
            bool isFirstRound,
            Action onFinished,
            Action onBannerEnter = null,
            Action onBannerExit = null)
        {
            EnsureInitialized();

            if (roundBannerCoroutine != null)
            {
                StopCoroutine(roundBannerCoroutine);
                roundBannerCoroutine = null;
            }

            if (roundBanner == null || !gameObject.activeInHierarchy)
            {
                ResetRoundBannerVisuals();
                onBannerExit?.Invoke();
                onFinished?.Invoke();
                return;
            }

            if (roundBannerTitle != null)
                roundBannerTitle.text = $"ROUND {Mathf.Max(1, roundNumber)} DE {Mathf.Max(1, totalRounds)}";
            if (roundBannerPlayerName != null)
                roundBannerPlayerName.text = (string.IsNullOrWhiteSpace(playerName) ? "CANDIDATO" : playerName.Trim()).ToUpperInvariant();
            if (roundBannerRivalName != null)
                roundBannerRivalName.text = (string.IsNullOrWhiteSpace(rivalName) ? "OPONENTE" : rivalName.Trim()).ToUpperInvariant();
            if (roundBannerPlayerScore != null)
                roundBannerPlayerScore.text = Mathf.Max(0, playerMd5Score).ToString();
            if (roundBannerRivalScore != null)
                roundBannerRivalScore.text = Mathf.Max(0, rivalMd5Score).ToString();

            roundBannerCoroutine = StartCoroutine(PlayRoundBannerRoutine(isFirstRound, onFinished, onBannerEnter, onBannerExit));
        }

        private IEnumerator PlayRoundBannerRoutine(bool isFirstRound, Action onFinished, Action onBannerEnter, Action onBannerExit)
        {
            float offX = root != null && !float.IsNaN(root.resolvedStyle.width) && root.resolvedStyle.width > 0f
                ? root.resolvedStyle.width
                : 1920f;

            // 1) Roda de ações: no primeiro round já começa oculta; nos seguintes desce com fade-out
            if (wheel != null)
            {
                if (!isFirstRound)
                {
                    float hideDur = 0.26f;
                    float el = 0f;
                    while (el < hideDur)
                    {
                        el += Time.unscaledDeltaTime;
                        float u = Mathf.Clamp01(el / hideDur);
                        float q = u * u;
                        wheel.style.translate = new StyleTranslate(new Translate(0f, Mathf.Lerp(0f, 80f, q)));
                        wheel.style.opacity = 1f - q;
                        yield return null;
                    }
                }
                wheel.style.translate = new StyleTranslate(new Translate(0f, 80f));
                wheel.style.opacity = 0f;
            }

            // 2) Ativa câmera dividida + divisória e entra faixa azul da direita para a esquerda
            splitDivider?.RemoveFromClassList("hidden");
            onBannerEnter?.Invoke();
            roundBanner.RemoveFromClassList("hidden");
            roundBanner.style.translate = new StyleTranslate(new Translate(offX, 0f));

            float enterDur = 0.42f;
            float elapsed = 0f;
            while (elapsed < enterDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = EaseOutCubic(Mathf.Clamp01(elapsed / enterDur));
                roundBanner.style.translate = new StyleTranslate(new Translate(Mathf.Lerp(offX, 0f, u), 0f));
                yield return null;
            }
            roundBanner.style.translate = new StyleTranslate(new Translate(0f, 0f));

            // 3) Pausa de leitura
            yield return new WaitForSecondsRealtime(1.55f);

            // 4) Faixa azul sai para a esquerda
            float exitDur = 0.38f;
            elapsed = 0f;
            while (elapsed < exitDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / exitDur);
                float eased = u * u * u;
                roundBanner.style.translate = new StyleTranslate(new Translate(Mathf.Lerp(0f, -offX, eased), 0f));
                yield return null;
            }
            roundBanner.AddToClassList("hidden");
            roundBanner.style.translate = StyleKeyword.Null;
            splitDivider?.AddToClassList("hidden");
            onBannerExit?.Invoke();

            // 5) Roda de ações sobe com fade-in
            if (wheel != null)
            {
                float showDur = 0.32f;
                elapsed = 0f;
                while (elapsed < showDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = EaseOutCubic(Mathf.Clamp01(elapsed / showDur));
                    wheel.style.translate = new StyleTranslate(new Translate(0f, Mathf.Lerp(80f, 0f, u)));
                    wheel.style.opacity = u;
                    yield return null;
                }
                wheel.style.translate = StyleKeyword.Null;
                wheel.style.opacity = 1f;
            }

            roundBannerCoroutine = null;
            onFinished?.Invoke();
        }

        private void ResetRoundBannerVisuals()
        {
            splitDivider?.AddToClassList("hidden");
            if (roundBanner != null)
            {
                roundBanner.AddToClassList("hidden");
                roundBanner.style.translate = StyleKeyword.Null;
            }
            if (wheel != null)
            {
                wheel.style.translate = StyleKeyword.Null;
                wheel.style.opacity = 1f;
            }
        }

        /// <summary>
        /// Exibe o resumo ao final das 5 MD3 (mostra apenas rodadas vencidas, NUNCA os pontos ocultos).
        /// </summary>
        public void ShowSummary(int md3Wins, int totalMd3, string rivalDisplayName)
        {
            EnsureInitialized();
            SetActionsInteractable(false);
            isSummaryVisible = true;

            if (summaryTitle != null)
                summaryTitle.text = "DEBATE ENCERRADO";

            if (summaryScore != null)
                summaryScore.text = $"{md3Wins}/{totalMd3} RODADAS VENCIDAS";

            if (summaryBody != null)
            {
                string rivalName = string.IsNullOrEmpty(rivalDisplayName) ? "seu rival" : rivalDisplayName;
                summaryBody.text =
                    $"Contra {rivalName}.\n" +
                    "O resultado será revelado na apuração em Dezembro.";
            }

            if (summaryOverlay != null)
                summaryOverlay.RemoveFromClassList("hidden");
        }

        private void OnAttackClicked() => TriggerAction(DebateAction.Attack);
        private void OnDefendClicked() => TriggerAction(DebateAction.Defend);
        private void OnManipulateClicked() => TriggerAction(DebateAction.Manipulate);

        private void TriggerAction(DebateAction action)
        {
            if (!isInputEnabled || isSummaryVisible) return;
            OnActionSelected?.Invoke(action);
        }

        private void OnContinueClicked()
        {
            if (!isSummaryVisible) return;
            isSummaryVisible = false;
            OnExitRequested?.Invoke();
        }
    }
}
