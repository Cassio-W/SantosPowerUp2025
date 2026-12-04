using System;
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
        private Label rivalNameLabel;
        private Label relationLabel;
        private Label roundLabel;
        private Label playerScoreLabel;
        private Label rivalScoreLabel;
        private Label duelCounterLabel;

        private Label revealTierLabel;
        private VisualElement probRowAttack, probRowDefend, probRowManipulate;
        private VisualElement probFillAttack, probFillDefend, probFillManipulate;
        private Label probValAttack, probValDefend, probValManipulate;

        private Label outcomeBannerLabel;
        private Label rivalLineLabel;

        private Button btnAttack, btnDefend, btnManipulate;
        private readonly List<Label> md3Pips = new List<Label>();

        private VisualElement summaryOverlay;
        private Label summaryTitle;
        private Label summaryBody;
        private Button btnContinue;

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

        private void Update()
        {
            if (!Application.isPlaying) return;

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

            rivalNameLabel = root.Q<Label>("debate-rival-name");
            relationLabel = root.Q<Label>("debate-relation-label");
            roundLabel = root.Q<Label>("debate-round-label");
            playerScoreLabel = root.Q<Label>("debate-player-score");
            rivalScoreLabel = root.Q<Label>("debate-rival-score");
            duelCounterLabel = root.Q<Label>("debate-duel-counter");

            revealTierLabel = root.Q<Label>("debate-reveal-tier-label");
            probRowAttack = root.Q<VisualElement>("prob-row-attack");
            probRowDefend = root.Q<VisualElement>("prob-row-defend");
            probRowManipulate = root.Q<VisualElement>("prob-row-manipulate");
            probFillAttack = root.Q<VisualElement>("prob-fill-attack");
            probFillDefend = root.Q<VisualElement>("prob-fill-defend");
            probFillManipulate = root.Q<VisualElement>("prob-fill-manipulate");
            probValAttack = root.Q<Label>("prob-val-attack");
            probValDefend = root.Q<Label>("prob-val-defend");
            probValManipulate = root.Q<Label>("prob-val-manipulate");

            outcomeBannerLabel = root.Q<Label>("debate-outcome-banner");
            rivalLineLabel = root.Q<Label>("debate-rival-line");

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

            summaryOverlay = root.Q<VisualElement>("debate-summary-overlay");
            summaryTitle = root.Q<Label>("debate-summary-title");
            summaryBody = root.Q<Label>("debate-summary-body");
            btnContinue = root.Q<Button>("btn-debate-continue");
            if (btnContinue != null)
            {
                btnContinue.clicked -= OnContinueClicked;
                btnContinue.clicked += OnContinueClicked;
            }

            isInitialized = true;
            return true;
        }

        public void SetHeader(string rivalDisplayName, int rivalRelation)
        {
            EnsureInitialized();
            if (rivalNameLabel != null)
                rivalNameLabel.text = string.IsNullOrEmpty(rivalDisplayName) ? "OPONENTE" : rivalDisplayName.ToUpperInvariant();
            if (relationLabel != null)
                relationLabel.text = $"RELAÇÃO: {(rivalRelation >= 0 ? "+" : "")}{rivalRelation}";
        }

        public void RenderState(DebateSession session, RevealedProbabilities revealed)
        {
            EnsureInitialized();
            if (session == null) return;

            int roundDisplay = Math.Min(session.CurrentMd3Index + 1, session.TotalMd3Count);
            if (roundLabel != null)
                roundLabel.text = $"RODADA {roundDisplay} / {session.TotalMd3Count} • MD3";

            if (playerScoreLabel != null)
                playerScoreLabel.text = $"VOCÊ: {session.PlayerScoreInCurrentMd3}";

            if (rivalScoreLabel != null)
                rivalScoreLabel.text = $"{session.RivalScoreInCurrentMd3} :RIVAL";

            if (duelCounterLabel != null)
                duelCounterLabel.text = $"DUELO {Math.Min(session.CurrentDuelIndex + 1, session.MaxDuelsPerMd3)} / {session.MaxDuelsPerMd3}";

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
            if (revealed == null) return;

            if (revealTierLabel != null)
            {
                revealTierLabel.text = revealed.revealLevel switch
                {
                    DebateRevealLevel.Hidden => "LEITURA: OCULTA",
                    DebateRevealLevel.TopActionOnly => "LEITURA: TENDÊNCIA",
                    DebateRevealLevel.RoundedPercentages => "LEITURA: APROXIMADA",
                    DebateRevealLevel.ExactPercentages => "LEITURA: EXATA",
                    _ => "LEITURA: OCULTA"
                };
            }

            ApplyProbRow(probRowAttack, probFillAttack, probValAttack, DebateAction.Attack, revealed);
            ApplyProbRow(probRowDefend, probFillDefend, probValDefend, DebateAction.Defend, revealed);
            ApplyProbRow(probRowManipulate, probFillManipulate, probValManipulate, DebateAction.Manipulate, revealed);
        }

        public void ShowDuelFeedback(DebateDuelReport report, string rivalLine)
        {
            EnsureInitialized();
            if (report == null) return;

            if (outcomeBannerLabel != null)
            {
                outcomeBannerLabel.RemoveFromClassList("banner-win");
                outcomeBannerLabel.RemoveFromClassList("banner-lose");
                outcomeBannerLabel.RemoveFromClassList("banner-tie");

                string actionsText = $"VOCÊ: {report.playerAction.DisplayName().ToUpperInvariant()}  ×  RIVAL: {report.rivalAction.DisplayName().ToUpperInvariant()}";

                if (report.md3TimedOutByTieLimit)
                {
                    outcomeBannerLabel.text = $"{actionsText} — LIMITE DE EMPATES ATINGIDO (MD3 PERDIDA)";
                    outcomeBannerLabel.AddToClassList("banner-lose");
                }
                else if (report.md3JustFinished)
                {
                    outcomeBannerLabel.text = report.md3PlayerWon
                        ? $"{actionsText} — RODADA MD3 {report.md3Index + 1} CONQUISTADA!"
                        : $"{actionsText} — RODADA MD3 {report.md3Index + 1} PERDIDA!";
                    outcomeBannerLabel.AddToClassList(report.md3PlayerWon ? "banner-win" : "banner-lose");
                }
                else if (report.duelOutcome == DebateDuelOutcome.PlayerWin)
                {
                    outcomeBannerLabel.text = $"{actionsText} — PONTO SEU! ({report.playerScoreInMd3} × {report.rivalScoreInMd3})";
                    outcomeBannerLabel.AddToClassList("banner-win");
                }
                else if (report.duelOutcome == DebateDuelOutcome.RivalWin)
                {
                    outcomeBannerLabel.text = $"{actionsText} — PONTO DO RIVAL! ({report.playerScoreInMd3} × {report.rivalScoreInMd3})";
                    outcomeBannerLabel.AddToClassList("banner-lose");
                }
                else
                {
                    outcomeBannerLabel.text = $"{actionsText} — EMPATE! DUELO REPETIDO.";
                    outcomeBannerLabel.AddToClassList("banner-tie");
                }
            }

            if (rivalLineLabel != null)
            {
                rivalLineLabel.text = string.IsNullOrEmpty(rivalLine)
                    ? "O adversário rebateu sua fala sob os holofotes."
                    : $"\"{rivalLine}\"";
            }
        }

        public void SetActionsInteractable(bool interactable)
        {
            isInputEnabled = interactable;
            btnAttack?.SetEnabled(interactable);
            btnDefend?.SetEnabled(interactable);
            btnManipulate?.SetEnabled(interactable);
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
                summaryTitle.text = $"DEBATE ENCERRADO — {md3Wins}/{totalMd3} MD3 VENCIDAS";

            if (summaryBody != null)
            {
                string rivalName = string.IsNullOrEmpty(rivalDisplayName) ? "seu rival" : rivalDisplayName;
                summaryBody.text =
                    $"Você venceu {md3Wins} de {totalMd3} rodadas contra {rivalName}.\n" +
                    "O impacto exato do seu desempenho no debate será revelado apenas na apuração final das urnas em Dezembro.";
            }

            if (summaryOverlay != null)
                summaryOverlay.RemoveFromClassList("hidden");
        }

        private static void ApplyProbRow(
            VisualElement row,
            VisualElement fill,
            Label valLabel,
            DebateAction action,
            RevealedProbabilities revealed)
        {
            if (valLabel != null)
                valLabel.text = revealed.FormatForAction(action);

            if (fill != null)
            {
                float widthPct = revealed.hasPercentages
                    ? Mathf.Clamp(revealed.GetDisplayedPercent(action), 0, 100)
                    : (revealed.revealLevel == DebateRevealLevel.TopActionOnly && revealed.hasTopAction && revealed.topAction == action ? 100f : 0f);
                fill.style.width = new Length(widthPct, LengthUnit.Percent);
            }

            if (row != null)
            {
                bool highlight = revealed.hasTopAction && revealed.topAction == action;
                if (highlight) row.AddToClassList("prob-highlight");
                else row.RemoveFromClassList("prob-highlight");
            }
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
