using System;
using System.Collections.Generic;
using Mandato.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    public partial class RetroMonitorPresenter
    {
        [Header("Detalhe de Atributo (Aba Governo)")]
        [SerializeField] private int statDetailMoveSteps = 5;
        [SerializeField] private float statDetailStepInterval = 0.04f;
        [SerializeField] private int statChartDrawSteps = 10;
        [SerializeField] private float statChartStepInterval = 0.025f;

        private readonly struct StatInfo
        {
            public readonly string Title;
            public readonly string Summary;

            public StatInfo(string title, string summary)
            {
                Title = title;
                Summary = summary;
            }
        }

        private static readonly string[] StatIconClasses =
        {
            "stat-icon-nature",
            "stat-icon-economy",
            "stat-icon-relations",
            "stat-icon-people",
            "stat-icon-corruption"
        };

        private static readonly Dictionary<StatId, StatInfo> StatInfos = new Dictionary<StatId, StatInfo>
        {
            {
                StatId.ClimaticChanges,
                new StatInfo(
                    "NATUREZA",
                    "Meio ambiente e clima do pais. Sobe com preservacao e energia limpa. Cai com desmatamento, mineracao e obras pesadas. Se zerar, o mandato acaba."
                )
            },
            {
                StatId.Economy,
                new StatInfo(
                    "ECONOMIA",
                    "Caixa do governo, empregos e dinheiro circulando. Sobe com comercio e reformas. Cai com gastos sociais, guerra e fundos de campanha. Se zerar, o pais quebra."
                )
            },
            {
                StatId.InternationalRelations,
                new StatInfo(
                    "RELACOES",
                    "Como o resto do mundo ve o seu governo. Sobe com acordos e diplomacia. Cai com brigas, sancoes e guerras. Se zerar, voce perde o mandato."
                )
            },
            {
                StatId.PopularApproval,
                new StatInfo(
                    "POPULACAO",
                    "Humor das ruas e apoio popular. Sobe com programas sociais e servicos publicos. Cai com cortes, escandalos e recrutamento. Se zerar, vem impeachment."
                )
            },
            {
                StatId.Corruption,
                new StatInfo(
                    "CORRUPCAO",
                    "Esquemas e desvios no governo - quanto menor, melhor. Sobe com acordos escusos e fundos de campanha. Cai com fiscalizacao e transparencia. Em 100%, o governo cai."
                )
            }
        };

        private enum StatDetailState
        {
            Closed,
            Opening,
            Open,
            Closing
        }

        private VisualElement statDetailView;
        private VisualElement statDetailSlot;
        private VisualElement statDetailInfoPanel;
        private VisualElement statDetailChartPanel;
        private VisualElement statDetailCard;
        private VisualElement statDetailFill;
        private VisualElement statDetailIcon;

        private Label statDetailTitle;
        private Label statDetailDescription;
        private Label statDetailValue;
        private Label statChartYMax;
        private Label statChartYMid;
        private Label statChartXStart;
        private Label statChartXEnd;

        private StatHistoryChart statChart;

        private StatDetailState statDetailState = StatDetailState.Closed;
        private StatId statDetailStat;
        private VisualElement statDetailSourceCard;
        private IVisualElementScheduledItem statDetailMoveSchedule;
        private IVisualElementScheduledItem statChartDrawSchedule;
        private readonly List<int> statHistoryBuffer = new List<int>(64);
        private RunSnapshot lastSnapshot;

        private void CacheStatDetailElements()
        {
            PauseStatDetailSchedules();
            statDetailState = StatDetailState.Closed;
            statDetailSourceCard = null;

            statDetailView = root.Q<VisualElement>("stat-detail-view");
            statDetailSlot = root.Q<VisualElement>("stat-detail-card-slot");
            statDetailInfoPanel = root.Q<VisualElement>("stat-detail-info-panel");
            statDetailChartPanel = root.Q<VisualElement>("stat-detail-chart-panel");
            statDetailCard = root.Q<VisualElement>("stat-detail-card");
            statDetailFill = root.Q<VisualElement>("stat-detail-fill");
            statDetailIcon = root.Q<VisualElement>("stat-detail-icon");

            statDetailTitle = root.Q<Label>("stat-detail-title");
            statDetailDescription = root.Q<Label>("stat-detail-description");
            statDetailValue = root.Q<Label>("stat-detail-value");
            statChartYMax = root.Q<Label>("stat-chart-y-max");
            statChartYMid = root.Q<Label>("stat-chart-y-mid");
            statChartXStart = root.Q<Label>("stat-chart-x-start");
            statChartXEnd = root.Q<Label>("stat-chart-x-end");

            var host = root.Q<VisualElement>("stat-chart-host");
            if (host != null)
            {
                host.Clear();
                statChart = new StatHistoryChart();
                host.Add(statChart);
            }
            else
            {
                statChart = null;
            }

            BindStatCardClick(appNature, StatId.ClimaticChanges);
            BindStatCardClick(appEconomy, StatId.Economy);
            BindStatCardClick(appRelations, StatId.InternationalRelations);
            BindStatCardClick(appPeople, StatId.PopularApproval);
            BindStatCardClick(appCorruption, StatId.Corruption);

            if (statDetailCard != null)
            {
                statDetailCard.userData = (Action)OnStatDetailBackClicked;
            }

            if (statDetailView != null)
            {
                statDetailView.userData = (Action)OnStatDetailBackClicked;
            }

            if (statDetailSlot != null)
            {
                statDetailSlot.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    if (statDetailState == StatDetailState.Open)
                    {
                        ApplyStatCardRect(statDetailSlot.layout);
                    }
                });
            }

            SetElementVisible(statDetailView, false);
        }

        private void BindStatCardClick(VisualElement card, StatId id)
        {
            if (card == null) return;
            card.userData = (Action)(() => OnStatCardClicked(id, card));
        }

        private void OnStatCardClicked(StatId id, VisualElement card)
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;

            if (!isInteractable || activeTab != MonitorTab.Government || statDetailState != StatDetailState.Closed)
                return;

            if (card == null || statDetailView == null || statDetailSlot == null ||
                statDetailCard == null || statDetailInfoPanel == null || statDetailChartPanel == null)
                return;

            PlayTypewriterSound();
            OpenStatDetail(id, card);
        }

        private void OpenStatDetail(StatId id, VisualElement card)
        {
            statDetailStat = id;
            statDetailSourceCard = card;

            wasHoveringGovNature = wasHoveringGovEconomy = wasHoveringGovRelations = wasHoveringGovPeople = wasHoveringGovCorruption = false;
            CancelRetroReveal(hoverTagNature);
            CancelRetroReveal(hoverTagEconomy);
            CancelRetroReveal(hoverTagRelations);
            CancelRetroReveal(hoverTagPeople);
            CancelRetroReveal(hoverTagCorruption);

            PopulateStatDetail(id, forAnimation: true);

            SetElementVisible(statDetailView, true);
            statDetailInfoPanel.style.visibility = Visibility.Hidden;
            statDetailChartPanel.style.visibility = Visibility.Hidden;
            statDetailCard.style.visibility = Visibility.Hidden;

            statDetailState = StatDetailState.Opening;
            PauseStatDetailSchedules();

            float waitStart = Time.unscaledTime;
            statDetailMoveSchedule = statDetailView.schedule.Execute(() =>
            {
                if (statDetailSlot.layout.width <= 1f && Time.unscaledTime - waitStart < 0.2f)
                    return;

                if (statDetailMoveSchedule != null)
                {
                    statDetailMoveSchedule.Pause();
                    statDetailMoveSchedule = null;
                }

                Rect from = statDetailView.WorldToLocal(card.worldBound);
                Rect to = statDetailSlot.layout;
                statDetailCard.style.visibility = StyleKeyword.Null;
                PlayStatCardStepMotion(from, to, OnStatDetailOpened);
            }).Every(0);
        }

        private void PlayStatCardStepMotion(Rect from, Rect to, Action onComplete)
        {
            if (statDetailMoveSchedule != null)
            {
                statDetailMoveSchedule.Pause();
                statDetailMoveSchedule = null;
            }

            if (statDetailCard == null || statDetailView == null)
            {
                onComplete?.Invoke();
                return;
            }

            int steps = Mathf.Max(1, statDetailMoveSteps);
            float interval = Mathf.Max(0.01f, statDetailStepInterval);
            int step = 0;
            float nextStepTime = Time.unscaledTime + interval;

            ApplyStatCardRect(from);

            statDetailMoveSchedule = statDetailView.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextStepTime) return;

                step++;
                nextStepTime = Time.unscaledTime + interval;

                float t = Mathf.Clamp01((float)step / steps);
                var current = new Rect(
                    Mathf.Round(Mathf.Lerp(from.x, to.x, t)),
                    Mathf.Round(Mathf.Lerp(from.y, to.y, t)),
                    Mathf.Round(Mathf.Lerp(from.width, to.width, t)),
                    Mathf.Round(Mathf.Lerp(from.height, to.height, t))
                );
                ApplyStatCardRect(current);
                PlayTypewriterSound();

                if (step >= steps)
                {
                    if (statDetailMoveSchedule != null)
                    {
                        statDetailMoveSchedule.Pause();
                        statDetailMoveSchedule = null;
                    }
                    onComplete?.Invoke();
                }
            }).Every(0);
        }

        private void ApplyStatCardRect(Rect r)
        {
            if (statDetailCard == null) return;
            statDetailCard.style.left = r.x;
            statDetailCard.style.top = r.y;
            statDetailCard.style.width = r.width;
            statDetailCard.style.height = r.height;
            SetClass(statDetailCard, "stat-detail-card--row", r.width > r.height * 1.05f);
        }

        private void OnStatDetailOpened()
        {
            statDetailState = StatDetailState.Open;
            if (statDetailSlot != null)
            {
                ApplyStatCardRect(statDetailSlot.layout);
            }

            if (statDetailInfoPanel != null)
            {
                statDetailInfoPanel.style.visibility = StyleKeyword.Null;
                PlayRetroReveal(statDetailInfoPanel, isView: true, onComplete: OnStatInfoRevealed, speedMultiplier: 2.5f);
            }
            else
            {
                OnStatInfoRevealed();
            }
        }

        private void OnStatInfoRevealed()
        {
            if (statDetailState != StatDetailState.Open) return;

            if (statDetailChartPanel != null)
            {
                statDetailChartPanel.style.visibility = StyleKeyword.Null;
                PlayRetroReveal(statDetailChartPanel, isView: true, onComplete: PlayStatChartDraw, speedMultiplier: 3f);
            }
            else
            {
                PlayStatChartDraw();
            }
        }

        private void PlayStatChartDraw()
        {
            if (statChartDrawSchedule != null)
            {
                statChartDrawSchedule.Pause();
                statChartDrawSchedule = null;
            }

            if (statChart == null)
                return;

            int n = statChart.PointCount;
            if (n <= 1)
            {
                statChart.VisibleCount = n;
                if (statChart.CurrentMarker != null)
                {
                    PlayRetroBlink(statChart.CurrentMarker, 0.72f, 0.085f, hideWhenDone: false);
                }
                return;
            }

            int steps = Mathf.Clamp(statChartDrawSteps, 1, n);
            float interval = Mathf.Max(0.01f, statChartStepInterval);
            int step = 0;
            float nextStepTime = Time.unscaledTime;

            statChartDrawSchedule = statChart.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextStepTime) return;

                step++;
                nextStepTime = Time.unscaledTime + interval;
                statChart.VisibleCount = Mathf.CeilToInt(n * step / (float)steps);

                if (step >= steps)
                {
                    if (statChartDrawSchedule != null)
                    {
                        statChartDrawSchedule.Pause();
                        statChartDrawSchedule = null;
                    }
                    if (statChart.CurrentMarker != null)
                    {
                        PlayRetroBlink(statChart.CurrentMarker, 0.72f, 0.085f, hideWhenDone: false);
                    }
                }
            }).Every(0);
        }

        private void PopulateStatDetail(StatId id, bool forAnimation)
        {
            if (StatInfos.TryGetValue(id, out var info))
            {
                SetTextSafe(statDetailTitle, info.Title);
                SetTextSafe(statDetailDescription, info.Summary);
            }

            float currentFloat = GetTargetStatValue(id);
            int currentInt = Mathf.RoundToInt(currentFloat);

            SetTextSafe(statDetailValue, $"{currentInt}%");
            if (statDetailFill != null)
            {
                statDetailFill.style.height = Length.Percent(Mathf.Clamp(currentFloat, 0f, 100f));
            }

            if (statDetailIcon != null)
            {
                statDetailIcon.style.backgroundImage = StyleKeyword.Null;
                string activeIconClass = GetStatIconClass(id);
                for (int i = 0; i < StatIconClasses.Length; i++)
                {
                    SetClass(statDetailIcon, StatIconClasses[i], StatIconClasses[i] == activeIconClass);
                }
            }

            statHistoryBuffer.Clear();
            int firstMonth = lastSnapshot != null && lastSnapshot.MonthIndex > 0 ? lastSnapshot.MonthIndex : 1;
            int lastMonth = firstMonth;

            var history = lastSnapshot?.StatHistory;
            if (history != null && history.Count > 0)
            {
                firstMonth = history[0].monthIndex;
                lastMonth = history[history.Count - 1].monthIndex;
                for (int i = 0; i < history.Count; i++)
                {
                    statHistoryBuffer.Add(history[i].Get(id));
                }
                if (statHistoryBuffer[statHistoryBuffer.Count - 1] != currentInt)
                {
                    statHistoryBuffer.Add(currentInt);
                    if (lastSnapshot != null && lastSnapshot.MonthIndex > lastMonth)
                        lastMonth = lastSnapshot.MonthIndex;
                }
            }
            else
            {
                statHistoryBuffer.Add(currentInt);
            }

            int maxVal = statHistoryBuffer[0];
            for (int i = 1; i < statHistoryBuffer.Count; i++)
            {
                int v = statHistoryBuffer[i];
                if (v > maxVal) maxVal = v;
            }

            int scaleMax = Mathf.Max(100, maxVal);
            if (statChart != null)
            {
                statChart.SetData(statHistoryBuffer, scaleMax);
                statChart.VisibleCount = forAnimation ? 0 : statHistoryBuffer.Count;
            }

            SetTextSafe(statChartYMax, scaleMax.ToString());
            SetTextSafe(statChartYMid, (scaleMax / 2).ToString());
            SetTextSafe(statChartXStart, $"MES {firstMonth:D2}");
            SetTextSafe(statChartXEnd, $"MES {lastMonth:D2}");
        }

        private static string GetStatIconClass(StatId id)
        {
            return id switch
            {
                StatId.ClimaticChanges => "stat-icon-nature",
                StatId.Economy => "stat-icon-economy",
                StatId.InternationalRelations => "stat-icon-relations",
                StatId.PopularApproval => "stat-icon-people",
                StatId.Corruption => "stat-icon-corruption",
                _ => string.Empty
            };
        }

        private float GetTargetStatValue(StatId id)
        {
            return id switch
            {
                StatId.ClimaticChanges => targetNature,
                StatId.Economy => targetEconomy,
                StatId.InternationalRelations => targetRelations,
                StatId.PopularApproval => targetPeople,
                StatId.Corruption => targetCorruption,
                _ => 0f
            };
        }

        private void OnStatDetailBackClicked()
        {
            if (Time.frameCount == lastButtonClickFrame) return;
            lastButtonClickFrame = Time.frameCount;

            if (statDetailState != StatDetailState.Open) return;

            PlayTypewriterSound();
            CloseStatDetailAnimated();
        }

        private void CloseStatDetailAnimated()
        {
            statDetailState = StatDetailState.Closing;

            if (statChartDrawSchedule != null)
            {
                statChartDrawSchedule.Pause();
                statChartDrawSchedule = null;
            }

            if (statDetailInfoPanel != null)
            {
                CancelRetroReveal(statDetailInfoPanel, restoreText: true);
                statDetailInfoPanel.style.visibility = Visibility.Hidden;
            }

            if (statChart != null && statChart.CurrentMarker != null)
            {
                StopRetroBlink(statChart.CurrentMarker, resetOpacity: true);
            }

            if (statDetailChartPanel != null)
            {
                CancelRetroReveal(statDetailChartPanel, restoreText: true);
                statDetailChartPanel.style.visibility = Visibility.Hidden;
            }

            Rect from = statDetailSlot != null ? statDetailSlot.layout : default;
            Rect to = (statDetailSourceCard != null && statDetailView != null)
                ? statDetailView.WorldToLocal(statDetailSourceCard.worldBound)
                : from;

            PlayStatCardStepMotion(from, to, CloseStatDetailImmediate);
        }

        private void CloseStatDetailImmediate()
        {
            PauseStatDetailSchedules();

            if (statDetailInfoPanel != null)
            {
                CancelRetroReveal(statDetailInfoPanel, restoreText: true);
                statDetailInfoPanel.style.visibility = StyleKeyword.Null;
            }

            if (statDetailChartPanel != null)
            {
                CancelRetroReveal(statDetailChartPanel, restoreText: true);
                statDetailChartPanel.style.visibility = StyleKeyword.Null;
            }

            if (statChart != null && statChart.CurrentMarker != null)
            {
                StopRetroBlink(statChart.CurrentMarker, resetOpacity: true);
            }

            if (statDetailCard != null)
            {
                statDetailCard.style.visibility = StyleKeyword.Null;
                statDetailCard.style.left = StyleKeyword.Null;
                statDetailCard.style.top = StyleKeyword.Null;
                statDetailCard.style.width = StyleKeyword.Null;
                statDetailCard.style.height = StyleKeyword.Null;
                statDetailCard.RemoveFromClassList("stat-detail-card--row");
            }

            SetElementVisible(statDetailView, false);
            statDetailState = StatDetailState.Closed;
            statDetailSourceCard = null;
        }

        private void PauseStatDetailSchedules()
        {
            if (statDetailMoveSchedule != null)
            {
                statDetailMoveSchedule.Pause();
                statDetailMoveSchedule = null;
            }

            if (statChartDrawSchedule != null)
            {
                statChartDrawSchedule.Pause();
                statChartDrawSchedule = null;
            }
        }

        private void RefreshStatDetailIfOpen()
        {
            if (statDetailState != StatDetailState.Open) return;
            PopulateStatDetail(statDetailStat, forAnimation: false);
            if (statDetailSlot != null)
            {
                ApplyStatCardRect(statDetailSlot.layout);
            }
        }
    }
}
