using System;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    public class EndScreenPresenter : MonoBehaviour
    {
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset endScreenUxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        public event Action OnRestartRequested;
        public event Action OnMainMenuRequested;

        public bool IsVisible { get; private set; } = false;

        private VisualElement root;
        private VisualElement endScreenOverlay;
        private VisualElement endScreenContainer;
        private Label titleLabel;
        private Label stampLabel;
        private Label reasonLabel;
        private Label dateLabel;

        // Barras e Valores de Estatísticas
        private VisualElement barEconomy;
        private Label valEconomy;
        private VisualElement barApproval;
        private Label valApproval;
        private VisualElement barClimate;
        private Label valClimate;
        private VisualElement barRelations;
        private Label valRelations;
        private VisualElement barCorruption;
        private Label valCorruption;

        // Apuração Eleitoral 2029
        private VisualElement electionTallyCard;
        private Label electionTallyFormula;
        private Label electionTallySub;

        private Button btnRestart;
        private Button btnMainMenu;

        private void Awake()
        {
            EnsureDocumentSetup();
            CacheElements();
            Hide();
        }

        private void OnEnable()
        {
            EnsureDocumentSetup();
            CacheElements();
        }

        public void EnsureDocumentSetup()
        {
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInChildren<UIDocument>();
            }

            if (uiDocument == null)
            {
                uiDocument = gameObject.AddComponent<UIDocument>();
            }

            if (uiDocument.panelSettings == null)
            {
                if (panelSettings != null)
                {
                    uiDocument.panelSettings = panelSettings;
                }
                else
                {
#if UNITY_EDITOR
                    var screenPanel = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/Decision/DecisionPanelSettings.asset");
                    if (screenPanel != null) uiDocument.panelSettings = screenPanel;
#endif
                }
            }

            if (uiDocument.panelSettings != null && uiDocument.panelSettings.targetTexture == null)
            {
                uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                uiDocument.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                uiDocument.panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                uiDocument.panelSettings.match = 0.5f;
            }

            if (uiDocument.visualTreeAsset == null)
            {
                if (endScreenUxmlAsset != null)
                {
                    uiDocument.visualTreeAsset = endScreenUxmlAsset;
                }
                else
                {
#if UNITY_EDITOR
                    var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/EndScreen/EndScreenUI.uxml");
                    if (uxml != null) uiDocument.visualTreeAsset = uxml;
#endif
                }
            }

            uiDocument.sortingOrder = 100;

            if (uiDocument.rootVisualElement != null && uiDocument.visualTreeAsset != null && uiDocument.rootVisualElement.childCount == 0)
            {
                uiDocument.visualTreeAsset.CloneTree(uiDocument.rootVisualElement);
            }
        }

        private void CacheElements()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            root = uiDocument.rootVisualElement;

            if (root.childCount == 0 && uiDocument.visualTreeAsset != null)
            {
                uiDocument.visualTreeAsset.CloneTree(root);
            }

            endScreenOverlay = root.Q<VisualElement>("endscreen-overlay") ?? root;
            endScreenContainer = root.Q<VisualElement>("endscreen-container");
            titleLabel = root.Q<Label>("endscreen-title") ?? root.Q<Label>("title-gameover");
            stampLabel = root.Q<Label>("endscreen-stamp");
            reasonLabel = root.Q<Label>("endscreen-reason") ?? root.Q<Label>("reason-gameover");
            dateLabel = root.Q<Label>("endscreen-date");

            barEconomy = root.Q<VisualElement>("bar-economy");
            valEconomy = root.Q<Label>("val-economy");
            barApproval = root.Q<VisualElement>("bar-approval");
            valApproval = root.Q<Label>("val-approval");
            barClimate = root.Q<VisualElement>("bar-climate");
            valClimate = root.Q<Label>("val-climate");
            barRelations = root.Q<VisualElement>("bar-relations");
            valRelations = root.Q<Label>("val-relations");
            barCorruption = root.Q<VisualElement>("bar-corruption");
            valCorruption = root.Q<Label>("val-corruption");

            electionTallyCard = root.Q<VisualElement>("election-tally-card");
            electionTallyFormula = root.Q<Label>("election-tally-formula");
            electionTallySub = root.Q<Label>("election-tally-sub");

            btnRestart = root.Q<Button>("btn-restart") ?? root.Q<Button>("btn-jogar-novamente");
            btnMainMenu = root.Q<Button>("btn-main-menu") ?? root.Q<Button>("btn-menu");

            if (btnRestart != null)
            {
                btnRestart.clicked -= HandleRestart;
                btnRestart.clicked += HandleRestart;
            }

            if (btnMainMenu != null)
            {
                btnMainMenu.clicked -= HandleMainMenu;
                btnMainMenu.clicked += HandleMainMenu;
            }
        }

        public void ShowEndScreen(RunTermination termination, RunSnapshot finalSnapshot, EndingDefinition evaluatedEnding = null)
        {
            EnsureDocumentSetup();
            CacheElements();

            IsVisible = true;

            if (endScreenOverlay != null)
            {
                endScreenOverlay.RemoveFromClassList("hidden");
                endScreenOverlay.style.display = DisplayStyle.Flex;
                endScreenOverlay.style.opacity = 1f;
                endScreenOverlay.BringToFront();
            }

            bool isVictory = termination.IsVictory;
            var election = finalSnapshot?.Election;
            bool hasElectionOutcome = election != null && election.Outcome != ElectionOutcome.None;

            // 1. Título & Carimbo
            if (titleLabel != null)
            {
                string headline;
                if (evaluatedEnding != null && !string.IsNullOrEmpty(evaluatedEnding.title))
                {
                    headline = evaluatedEnding.title.ToUpperInvariant();
                }
                else if (hasElectionOutcome && election.Outcome == ElectionOutcome.Defeated)
                {
                    headline = "DERROTA ELEITORAL";
                }
                else if (hasElectionOutcome && election.Outcome == ElectionOutcome.SecretOverride)
                {
                    headline = "FINAL SECRETO!";
                }
                else
                {
                    headline = isVictory ? "MANDATO CUMPRIDO!" : "FIM DE GOVERNO";
                }

                titleLabel.text = headline;
                titleLabel.RemoveFromClassList("headline-victory");
                titleLabel.RemoveFromClassList("headline-defeat");
                titleLabel.AddToClassList(isVictory ? "headline-victory" : "headline-defeat");
            }

            if (stampLabel != null)
            {
                string stampText;
                if (hasElectionOutcome && election.Outcome == ElectionOutcome.SecretOverride)
                    stampText = "FINAL SECRETO";
                else if (hasElectionOutcome && election.Outcome == ElectionOutcome.Defeated)
                    stampText = "DERROTADO";
                else
                    stampText = isVictory ? "REELEITO" : DetermineDefeatStamp(termination.reason);

                stampLabel.text = stampText;
                stampLabel.RemoveFromClassList("stamp-victory");
                stampLabel.RemoveFromClassList("stamp-defeat");
                stampLabel.AddToClassList(isVictory ? "stamp-victory" : "stamp-defeat");
            }

            // 2. Causa / Motivo (usa epílogo do EndingDefinition se houver)
            if (reasonLabel != null)
            {
                if (evaluatedEnding != null && !string.IsNullOrEmpty(evaluatedEnding.epilogueText))
                {
                    reasonLabel.text = evaluatedEnding.epilogueText;
                }
                else
                {
                    reasonLabel.text = !string.IsNullOrEmpty(termination.reason)
                        ? termination.reason
                        : (isVictory ? "Você governou o Brasil por 4 anos completos e conduziu a nação através de grandes reformas." : "O governo ruiu diante de fortes crises institucionais.");
                }
            }

            // 2b. Apuração Eleitoral 2029 (revela Desempenho no Debate apenas aqui!)
            var stats = finalSnapshot?.Stats ?? new StatBlock();
            if (electionTallyCard != null)
            {
                if (hasElectionOutcome)
                {
                    electionTallyCard.RemoveFromClassList("hidden");
                    electionTallyCard.style.display = DisplayStyle.Flex;

                    if (electionTallyFormula != null)
                    {
                        electionTallyFormula.text =
                            $"Popularidade ({stats.popularApproval}) + Fundos ({election.CampaignFunds}) + " +
                            $"Debate ({election.DebatePerformance}) − Corrupção ({stats.corruption}) = " +
                            $"{election.FinalScore}  (Meta: >{election.Threshold})";
                    }

                    if (electionTallySub != null)
                    {
                        int totalMd3 = election.DebateMd3Results != null && election.DebateMd3Results.Length > 0
                            ? election.DebateMd3Results.Length
                            : 5;
                        string outcomeTag = election.Outcome switch
                        {
                            ElectionOutcome.Reelected => "REELEITO",
                            ElectionOutcome.SecretOverride => "SOBRESCRITO POR FINAL SECRETO",
                            ElectionOutcome.Defeated => "ABAIXO DA META",
                            _ => string.Empty
                        };
                        electionTallySub.text = $"Debate Presidencial: {election.DebateMd3Wins}/{totalMd3} MD3 vencidas • {outcomeTag}";
                    }
                }
                else
                {
                    electionTallyCard.AddToClassList("hidden");
                    electionTallyCard.style.display = DisplayStyle.None;
                }
            }

            // 3. Metadados e Datas
            if (dateLabel != null && finalSnapshot != null)
            {
                dateLabel.text = $"BRASÍLIA — {finalSnapshot.DisplayDate}";
            }

            // 4. Barras de Atributos Finais
            SetStatBar(barEconomy, valEconomy, stats.economy);
            SetStatBar(barApproval, valApproval, stats.popularApproval);
            SetStatBar(barClimate, valClimate, stats.climaticChanges);
            SetStatBar(barRelations, valRelations, stats.internationalRelations);
            SetStatBar(barCorruption, valCorruption, stats.corruption);
        }

        private void SetStatBar(VisualElement bar, Label label, int value)
        {
            int clamped = Mathf.Clamp(value, 0, 100);
            if (bar != null)
            {
                if (clamped <= 0)
                {
                    bar.style.display = DisplayStyle.None;
                    bar.style.width = Length.Percent(0);
                }
                else
                {
                    bar.style.display = DisplayStyle.Flex;
                    bar.style.width = Length.Percent(clamped);
                }
            }
            if (label != null)
            {
                label.text = $"{clamped}%";
            }
        }

        private string DetermineDefeatStamp(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "CASSADO";
            string lower = reason.ToLowerInvariant();
            if (lower.Contains("eleitoral") || lower.Contains("urnas")) return "DERROTADO";
            if (lower.Contains("impeachment") || lower.Contains("revolta")) return "IMPEACHMENT";
            if (lower.Contains("falência") || lower.Contains("econôm")) return "COLAPSO";
            if (lower.Contains("corrupção") || lower.Contains("escândalo")) return "ESCÂNDALO";
            if (lower.Contains("isolamento") || lower.Contains("sanções")) return "ISOLADO";
            if (lower.Contains("clima") || lower.Contains("ambiental")) return "DESASTRE";
            return "RENÚNCIA";
        }

        public void Hide()
        {
            IsVisible = false;
            CacheElements();
            if (endScreenOverlay != null)
            {
                endScreenOverlay.AddToClassList("hidden");
                endScreenOverlay.style.display = DisplayStyle.None;
                endScreenOverlay.style.opacity = 0f;
            }
        }

        private void HandleRestart()
        {
            if (OnRestartRequested != null)
            {
                OnRestartRequested.Invoke();
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void HandleMainMenu()
        {
            if (OnMainMenuRequested != null)
            {
                OnMainMenuRequested.Invoke();
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene(0);
            }
        }

        private void OnDestroy()
        {
            if (btnRestart != null) btnRestart.clicked -= HandleRestart;
            if (btnMainMenu != null) btnMainMenu.clicked -= HandleMainMenu;
        }
    }
}
