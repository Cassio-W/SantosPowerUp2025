using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using Mandato.Run;
using Mandato.UI;
using UnityEngine;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Estrutura de dados serializada para exibir em tempo real no Inspector do Unity
    /// todas as variáveis de estado, atributos, calendário, propostas, investimentos e
    /// modificadores rastreados pela partida (RunState e RunStateMachine).
    /// Suporta sincronização bidirecional: você pode alterar Atributos, Calendário e Eixo Político
    /// diretamente no Inspector e o jogo reagirá em tempo real.
    /// </summary>
    [Serializable]
    public class RunInspectorDebug
    {
        [Header("Opções de Edição (Debug In-Game)")]
        [Tooltip("Quando ativado, alterações manuais feitas no Inspector (Sliders de Mês, Atributos, etc.) serão aplicadas diretamente ao jogo.")]
        public bool enableInspectorTwoWaySync = true;

        [Header("1. Atributos da Presidência")]
        [SerializeField] private DebugStatsInspector stats = new DebugStatsInspector();

        [Header("2. Calendário e Data")]
        [SerializeField] private DebugCalendarInspector calendar = new DebugCalendarInspector();

        [Header("3. Carta Sorteada no Mês")]
        [SerializeField] private DebugCardInspector currentCard = new DebugCardInspector();

        [Header("4. Investimentos a Longo Prazo Ativos")]
        [SerializeField] private List<DebugInvestmentEntry> activeInvestments = new List<DebugInvestmentEntry>();

        [Header("5. Perks e Modificadores Ativos")]
        [SerializeField] private List<DebugPerkEntry> activePerks = new List<DebugPerkEntry>();

        [Header("6. Eventos e Guerra")]
        [SerializeField] private DebugEventsAndWarInspector eventsAndWar = new DebugEventsAndWarInspector();

        [Header("7. NPCs e Relações")]
        [SerializeField] private List<DebugNpcEntry> npcRelations = new List<DebugNpcEntry>();

        [Header("8. Estado Geral e Fluxo")]
        [SerializeField] private DebugRunOverviewInspector overview = new DebugRunOverviewInspector();

        [Header("9. Questlines (Debug)")]
        [SerializeField] private List<DebugQuestEntry> quests = new List<DebugQuestEntry>();

        [Header("10. Baralho e Ordem das Propostas (Debug)")]
        [SerializeField] private DebugDeckInspector deck = new DebugDeckInspector();

        public DebugStatsInspector Stats => stats;
        public DebugCalendarInspector Calendar => calendar;
        public DebugCardInspector CurrentCard => currentCard;
        public List<DebugInvestmentEntry> ActiveInvestments => activeInvestments;
        public List<DebugPerkEntry> ActivePerks => activePerks;
        public DebugEventsAndWarInspector EventsAndWar => eventsAndWar;
        public List<DebugNpcEntry> NpcRelations => npcRelations;
        public DebugRunOverviewInspector Overview => overview;
        public List<DebugQuestEntry> Quests => quests;
        public DebugDeckInspector Deck => deck;

        [NonSerialized] private int _lastKnownMonth = -1;
        [NonSerialized] private int _lastKnownStartYear = -1;
        [NonSerialized] private int _lastKnownTotalMonths = -1;

        [NonSerialized] private int _lastKnownClima = -1;
        [NonSerialized] private int _lastKnownRel = -1;
        [NonSerialized] private int _lastKnownApr = -1;
        [NonSerialized] private int _lastKnownEco = -1;
        [NonSerialized] private int _lastKnownCor = -1;

        [NonSerialized] private int _lastKnownPolX = int.MinValue;
        [NonSerialized] private int _lastKnownPolY = int.MinValue;

        [NonSerialized] private List<string> _lastKnownPriorityPile = new List<string>();

        [NonSerialized] private bool _isInitialized = false;

        /// <summary>
        /// Atualiza todas as variáveis serializadas no Inspector a partir do estado atual da partida,
        /// aplicando quaisquer alterações manuais feitas pelo usuário no Inspector de volta ao jogo.
        /// </summary>
        public void UpdateFrom(
            RunStateMachine stateMachine,
            RunCatalog catalog,
            UIModalCoordinator modalCoordinator,
            bool isPlayerHandRaised = false,
            bool isAwaitingSpace = false,
            Action onStatsModified = null,
            Action onCalendarModified = null)
        {
            if (stateMachine == null || stateMachine.RunState == null)
                return;

            var runState = stateMachine.RunState;

            // Inicialização do rastreador de mudanças
            if (!_isInitialized)
            {
                if (runState.calendar != null)
                {
                    _lastKnownMonth = runState.calendar.currentMonthIndex;
                    _lastKnownStartYear = runState.calendar.startYear;
                    _lastKnownTotalMonths = runState.calendar.totalMonths;
                    calendar.currentMonthIndex = _lastKnownMonth;
                    calendar.startYear = _lastKnownStartYear;
                    calendar.totalMonths = _lastKnownTotalMonths;
                }

                if (runState.stats != null)
                {
                    _lastKnownClima = runState.stats.climaticChanges;
                    _lastKnownRel = runState.stats.internationalRelations;
                    _lastKnownApr = runState.stats.popularApproval;
                    _lastKnownEco = runState.stats.economy;
                    _lastKnownCor = runState.stats.corruption;

                    stats.climaticChanges = _lastKnownClima;
                    stats.internationalRelations = _lastKnownRel;
                    stats.popularApproval = _lastKnownApr;
                    stats.economy = _lastKnownEco;
                    stats.corruption = _lastKnownCor;
                }

                if (runState.politicalAxis != null)
                {
                    _lastKnownPolX = runState.politicalAxis.x;
                    _lastKnownPolY = runState.politicalAxis.y;
                    stats.politicalEconomicX = _lastKnownPolX;
                    stats.politicalSocialY = _lastKnownPolY;
                }

                _isInitialized = true;
            }

            // 1. Calendário e Data (Bidirecional)
            if (runState.calendar != null)
            {
                if (enableInspectorTwoWaySync)
                {
                    bool calendarChangedByInspector = false;

                    // Mês Atual
                    if (runState.calendar.currentMonthIndex != _lastKnownMonth)
                    {
                        // O jogo avançou o mês internamente: atualiza o inspector
                        calendar.currentMonthIndex = runState.calendar.currentMonthIndex;
                        _lastKnownMonth = runState.calendar.currentMonthIndex;
                    }
                    else if (calendar.currentMonthIndex != _lastKnownMonth)
                    {
                        // O desenvolvedor alterou o slider no Inspector: atualiza o jogo!
                        int clampedMonth = Mathf.Clamp(calendar.currentMonthIndex, 1, Math.Max(1, runState.calendar.totalMonths));
                        calendar.currentMonthIndex = clampedMonth;
                        runState.calendar.currentMonthIndex = clampedMonth;
                        _lastKnownMonth = clampedMonth;
                        calendarChangedByInspector = true;
                    }

                    // Ano de Início
                    if (runState.calendar.startYear != _lastKnownStartYear)
                    {
                        calendar.startYear = runState.calendar.startYear;
                        _lastKnownStartYear = runState.calendar.startYear;
                    }
                    else if (calendar.startYear != _lastKnownStartYear && calendar.startYear > 1900)
                    {
                        runState.calendar.startYear = calendar.startYear;
                        _lastKnownStartYear = calendar.startYear;
                        calendarChangedByInspector = true;
                    }

                    // Total de Meses
                    if (runState.calendar.totalMonths != _lastKnownTotalMonths)
                    {
                        calendar.totalMonths = runState.calendar.totalMonths;
                        _lastKnownTotalMonths = runState.calendar.totalMonths;
                    }
                    else if (calendar.totalMonths != _lastKnownTotalMonths && calendar.totalMonths > 0)
                    {
                        runState.calendar.totalMonths = calendar.totalMonths;
                        _lastKnownTotalMonths = calendar.totalMonths;
                        calendarChangedByInspector = true;
                    }

                    if (calendarChangedByInspector)
                    {
                        onCalendarModified?.Invoke();
                    }
                }
                else
                {
                    calendar.currentMonthIndex = runState.calendar.currentMonthIndex;
                    calendar.startYear = runState.calendar.startYear;
                    calendar.totalMonths = runState.calendar.totalMonths;
                    _lastKnownMonth = runState.calendar.currentMonthIndex;
                    _lastKnownStartYear = runState.calendar.startYear;
                    _lastKnownTotalMonths = runState.calendar.totalMonths;
                }

                // Atualiza campos informativos derivados
                calendar.monthInYear = runState.calendar.MonthInYear;
                calendar.year = runState.calendar.Year;
                calendar.monthName = runState.calendar.MonthName;
                calendar.displayDate = runState.calendar.DisplayDate;
                calendar.remainingMonths = Math.Max(0, runState.calendar.totalMonths - runState.calendar.currentMonthIndex);
                calendar.isLastMonth = runState.calendar.IsLastMonth;
                calendar.isTermCompleted = runState.calendar.IsTermCompleted;
            }

            // 2. Atributos da Presidência (Bidirecional)
            if (runState.stats != null)
            {
                if (enableInspectorTwoWaySync)
                {
                    bool statsModifiedByInspector = false;

                    // Clima
                    if (runState.stats.climaticChanges != _lastKnownClima)
                    {
                        stats.climaticChanges = runState.stats.climaticChanges;
                        _lastKnownClima = runState.stats.climaticChanges;
                    }
                    else if (stats.climaticChanges != _lastKnownClima)
                    {
                        stats.climaticChanges = Mathf.Clamp(stats.climaticChanges, 0, 100);
                        runState.stats.climaticChanges = stats.climaticChanges;
                        _lastKnownClima = stats.climaticChanges;
                        statsModifiedByInspector = true;
                    }

                    // Relações Internacionais
                    if (runState.stats.internationalRelations != _lastKnownRel)
                    {
                        stats.internationalRelations = runState.stats.internationalRelations;
                        _lastKnownRel = runState.stats.internationalRelations;
                    }
                    else if (stats.internationalRelations != _lastKnownRel)
                    {
                        stats.internationalRelations = Mathf.Clamp(stats.internationalRelations, 0, 100);
                        runState.stats.internationalRelations = stats.internationalRelations;
                        _lastKnownRel = stats.internationalRelations;
                        statsModifiedByInspector = true;
                    }

                    // Aprovação Popular
                    if (runState.stats.popularApproval != _lastKnownApr)
                    {
                        stats.popularApproval = runState.stats.popularApproval;
                        _lastKnownApr = runState.stats.popularApproval;
                    }
                    else if (stats.popularApproval != _lastKnownApr)
                    {
                        stats.popularApproval = Mathf.Clamp(stats.popularApproval, 0, 100);
                        runState.stats.popularApproval = stats.popularApproval;
                        _lastKnownApr = stats.popularApproval;
                        statsModifiedByInspector = true;
                    }

                    // Economia
                    if (runState.stats.economy != _lastKnownEco)
                    {
                        stats.economy = runState.stats.economy;
                        _lastKnownEco = runState.stats.economy;
                    }
                    else if (stats.economy != _lastKnownEco)
                    {
                        stats.economy = Mathf.Clamp(stats.economy, 0, 100);
                        runState.stats.economy = stats.economy;
                        _lastKnownEco = stats.economy;
                        statsModifiedByInspector = true;
                    }

                    // Corrupção
                    if (runState.stats.corruption != _lastKnownCor)
                    {
                        stats.corruption = runState.stats.corruption;
                        _lastKnownCor = runState.stats.corruption;
                    }
                    else if (stats.corruption != _lastKnownCor)
                    {
                        stats.corruption = Mathf.Clamp(stats.corruption, 0, 100);
                        runState.stats.corruption = stats.corruption;
                        _lastKnownCor = stats.corruption;
                        statsModifiedByInspector = true;
                    }

                    if (statsModifiedByInspector)
                    {
                        onStatsModified?.Invoke();
                    }
                }
                else
                {
                    stats.climaticChanges = runState.stats.climaticChanges;
                    stats.internationalRelations = runState.stats.internationalRelations;
                    stats.popularApproval = runState.stats.popularApproval;
                    stats.economy = runState.stats.economy;
                    stats.corruption = runState.stats.corruption;

                    _lastKnownClima = stats.climaticChanges;
                    _lastKnownRel = stats.internationalRelations;
                    _lastKnownApr = stats.popularApproval;
                    _lastKnownEco = stats.economy;
                    _lastKnownCor = stats.corruption;
                }
            }

            // Eixo Político (Bidirecional)
            if (runState.politicalAxis != null)
            {
                if (enableInspectorTwoWaySync)
                {
                    if (runState.politicalAxis.x != _lastKnownPolX)
                    {
                        stats.politicalEconomicX = runState.politicalAxis.x;
                        _lastKnownPolX = runState.politicalAxis.x;
                    }
                    else if (stats.politicalEconomicX != _lastKnownPolX)
                    {
                        stats.politicalEconomicX = Mathf.Clamp(stats.politicalEconomicX, -10, 10);
                        runState.politicalAxis.x = stats.politicalEconomicX;
                        _lastKnownPolX = stats.politicalEconomicX;
                    }

                    if (runState.politicalAxis.y != _lastKnownPolY)
                    {
                        stats.politicalSocialY = runState.politicalAxis.y;
                        _lastKnownPolY = runState.politicalAxis.y;
                    }
                    else if (stats.politicalSocialY != _lastKnownPolY)
                    {
                        stats.politicalSocialY = Mathf.Clamp(stats.politicalSocialY, -10, 10);
                        runState.politicalAxis.y = stats.politicalSocialY;
                        _lastKnownPolY = stats.politicalSocialY;
                    }
                }
                else
                {
                    stats.politicalEconomicX = runState.politicalAxis.x;
                    stats.politicalSocialY = runState.politicalAxis.y;
                    _lastKnownPolX = stats.politicalEconomicX;
                    _lastKnownPolY = stats.politicalSocialY;
                }

                stats.politicalQuadrant = runState.politicalAxis.Quadrant;
                stats.isPoliticalLocked = runState.politicalAxis.isLocked;
            }

            // 3. Carta Sorteada no Mês
            var card = stateMachine.CurrentCard;
            if (card != null)
            {
                currentCard.hasActiveCard = true;
                currentCard.cardId = card.id ?? string.Empty;
                currentCard.title = card.title ?? string.Empty;
                currentCard.npcName = card.npc != null ? card.npc.name : (!string.IsNullOrEmpty(card.npcId) ? card.npcId : "Desconhecido");
                currentCard.npcId = card.GetNpcId();
                currentCard.category = card.categoryTag ?? string.Empty;
                currentCard.description = card.description ?? string.Empty;
                currentCard.leftChoiceLabel = card.leftChoice?.label ?? "Aprovar";
                currentCard.rightChoiceLabel = card.rightChoice?.label ?? "Rejeitar";
                currentCard.isTutorial = card.isTutorial;
                currentCard.isRoutineCard = (card.id == "CRD_FALLBACK_ROUTINE");
            }
            else
            {
                currentCard.hasActiveCard = false;
                currentCard.cardId = "(Nenhuma carta sorteada no momento)";
                currentCard.title = string.Empty;
                currentCard.npcName = string.Empty;
                currentCard.npcId = string.Empty;
                currentCard.category = string.Empty;
                currentCard.description = string.Empty;
                currentCard.leftChoiceLabel = string.Empty;
                currentCard.rightChoiceLabel = string.Empty;
                currentCard.isTutorial = false;
                currentCard.isRoutineCard = false;
            }

            // 4. Investimentos a Longo Prazo Ativos
            activeInvestments.Clear();
            if (runState.activeInvestments != null)
            {
                for (int i = 0; i < runState.activeInvestments.Count; i++)
                {
                    var inv = runState.activeInvestments[i];
                    if (inv == null) continue;

                    string invTitle = inv.investmentId;
                    string costStr = "-";
                    if (catalog?.Investments != null && catalog.Investments.TryGetValue(inv.investmentId, out var def) && def != null)
                    {
                        if (!string.IsNullOrEmpty(def.title)) invTitle = def.title;
                        if (def.costPerMonth != null)
                        {
                            costStr = $"Clima:{def.costPerMonth.climaticChanges} Rel:{def.costPerMonth.internationalRelations} Apr:{def.costPerMonth.popularApproval} Eco:{def.costPerMonth.economy}";
                        }
                    }

                    int elapsed = Math.Max(0, inv.totalMonths - inv.remainingMonths);
                    activeInvestments.Add(new DebugInvestmentEntry
                    {
                        investmentId = inv.investmentId,
                        title = invTitle,
                        remainingMonths = inv.remainingMonths,
                        totalMonths = inv.totalMonths,
                        progress = $"{elapsed}/{inv.totalMonths} meses decorridos ({inv.remainingMonths} restantes)",
                        costPerMonth = costStr,
                        isCancelled = inv.isCancelled,
                        isCompleted = inv.IsCompleted
                    });
                }
            }

            // 5. Perks e Modificadores Ativos
            activePerks.Clear();
            if (runState.activePerks != null)
            {
                for (int i = 0; i < runState.activePerks.Count; i++)
                {
                    var perk = runState.activePerks[i];
                    if (perk == null) continue;

                    string perkTitle = perk.perkId;
                    string perkDeltas = "-";
                    if (catalog?.Perks != null && catalog.Perks.TryGetValue(perk.perkId, out var def) && def != null)
                    {
                        if (!string.IsNullOrEmpty(def.title)) perkTitle = def.title;
                        if (def.statDeltasPerMonth != null)
                        {
                            perkDeltas = $"Clima:{def.statDeltasPerMonth.climaticChanges} Rel:{def.statDeltasPerMonth.internationalRelations} Apr:{def.statDeltasPerMonth.popularApproval} Eco:{def.statDeltasPerMonth.economy}";
                        }
                    }

                    string durationText = perk.remainingMonths <= 0 ? "Permanente" : $"{perk.remainingMonths} meses restantes";
                    activePerks.Add(new DebugPerkEntry
                    {
                        perkId = perk.perkId,
                        title = perkTitle,
                        remainingMonths = perk.remainingMonths,
                        timesUsed = perk.timesUsed,
                        duration = durationText,
                        monthlyDeltas = perkDeltas
                    });
                }
            }

            // 6. Eventos e Guerra
            eventsAndWar.scheduledNextEventId = runState.scheduledEventId ?? string.Empty;
            if (runState.scheduledEventsByMonth != null && runState.scheduledEventsByMonth.Count > 0)
            {
                var parts = new List<string>();
                foreach (var kvp in runState.scheduledEventsByMonth)
                {
                    parts.Add($"Mês {kvp.Key}: {kvp.Value}");
                }
                eventsAndWar.scheduledEventsByMonthSummary = string.Join(" | ", parts);
            }
            else
            {
                eventsAndWar.scheduledEventsByMonthSummary = "(Nenhum evento agendado por mês)";
            }

            eventsAndWar.activeEvents.Clear();
            if (runState.activeEvents != null)
            {
                for (int i = 0; i < runState.activeEvents.Count; i++)
                {
                    var ev = runState.activeEvents[i];
                    if (ev != null)
                    {
                        eventsAndWar.activeEvents.Add(new DebugActiveEventEntry
                        {
                            eventId = ev.eventId,
                            remainingMonths = ev.remainingMonths
                        });
                    }
                }
            }

            if (runState.war != null)
            {
                eventsAndWar.isWarActive = runState.war.isActive;
                eventsAndWar.warLevel = runState.war.level.ToString();
                eventsAndWar.targetCountryId = runState.war.targetId ?? string.Empty;
                eventsAndWar.warProgress = runState.war.progress;
                eventsAndWar.monthsInWar = runState.war.monthsInWar;
                eventsAndWar.warOutcome = runState.war.outcome.ToString();
                eventsAndWar.warTechnology = runState.war.technology;
                eventsAndWar.warTroops = runState.war.troops;
                eventsAndWar.investedThisMonth = runState.war.investedThisMonth;
            }
            eventsAndWar.pendingWarLevel = runState.pendingWarLevel.ToString();
            eventsAndWar.pendingWarTargetId = runState.pendingWarTargetId ?? string.Empty;

            if (runState.election != null)
            {
                eventsAndWar.isElectionActive = runState.election.isActive;
                eventsAndWar.isConversionUnlocked = runState.election.isConversionUnlocked;
                eventsAndWar.campaignFunds = runState.election.campaignFunds;
                eventsAndWar.electionVisibleScore = ElectionRules.ComputeVisibleScore(runState);
                eventsAndWar.electionRivalNpcId = runState.election.rivalNpcId ?? string.Empty;
                eventsAndWar.debateCompleted = runState.election.debateCompleted;
                eventsAndWar.debatePerformanceHidden = runState.election.debatePerformance;
                eventsAndWar.electionOutcome = runState.election.outcome.ToString();
                eventsAndWar.electionFinalScore = runState.election.finalScore;
            }

            // 7. NPCs e Relações
            npcRelations.Clear();
            if (runState.npcStates != null)
            {
                foreach (var kvp in runState.npcStates)
                {
                    var npc = kvp.Value;
                    if (npc == null) continue;

                    string npcName = npc.npcId;
                    if (catalog?.Npcs != null && catalog.Npcs.TryGetValue(npc.npcId, out var def) && def != null && !string.IsNullOrEmpty(def.name))
                    {
                        npcName = def.name;
                    }

                    npcRelations.Add(new DebugNpcEntry
                    {
                        npcId = npc.npcId,
                        npcName = npcName,
                        relationScore = npc.relationScore,
                        isMet = npc.isMet,
                        interactions = npc.interactionCount,
                        suspendedMonths = npc.suspendedMonths,
                        isDead = npc.isDead,
                        isRemoved = npc.isRemoved
                    });
                }
            }

            // 8. Estado Geral e Fluxo
            overview.currentPhase = stateMachine.CurrentPhase.ToString();
            overview.interactionContext = modalCoordinator != null ? modalCoordinator.CurrentContext.ToString() : "Nenhum";
            overview.terminationStatus = runState.termination.status.ToString();
            overview.terminationReason = runState.termination.reason ?? string.Empty;
            overview.seed = runState.seed;
            overview.activeCharacterId = runState.activeCharacterId ?? string.Empty;
            overview.preventStatLossThisMonth = runState.preventStatLossThisMonth;
            overview.isPlayerHandRaised = isPlayerHandRaised;
            overview.isAwaitingSpaceForNextNpc = isAwaitingSpace;
            overview.pastDecisionsCount = runState.pastDecisions != null ? runState.pastDecisions.Count : 0;

            if (runState.pastDecisions != null && runState.pastDecisions.Count > 0)
            {
                var last = runState.pastDecisions[runState.pastDecisions.Count - 1];
                string action = last.isApproved ? "APROVADA" : "REJEITADA";
                overview.lastDecisionSummary = $"Mês {last.monthIndex}: [{action}] {last.title} ({last.npcName})";
            }
            else
            {
                overview.lastDecisionSummary = "(Nenhuma decisão tomada ainda)";
            }

            // 9. Questlines (Debug in-place para preservar foldouts e checkboxes no Inspector)
            SyncQuestDebugEntries(stateMachine, catalog, onStatsModified);

            // 10. Baralho e Ordem das Propostas (Debug)
            UpdateDeckDebug(stateMachine, catalog);
        }

        private void SyncQuestDebugEntries(RunStateMachine stateMachine, RunCatalog catalog, Action onStatsModified)
        {
            if (catalog?.Quests == null || stateMachine?.RunState == null)
            {
                quests.Clear();
                return;
            }

            var runState = stateMachine.RunState;
            var deckState = stateMachine.DeckState;

            var existingById = new Dictionary<string, DebugQuestEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in quests)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.questId))
                    existingById[entry.questId] = entry;
            }

            var ordered = new List<DebugQuestEntry>(catalog.Quests.Count);
            foreach (var kvp in catalog.Quests)
            {
                string qId = kvp.Key;
                QuestDefinition qDef = kvp.Value;
                if (qDef == null) continue;

                if (!existingById.TryGetValue(qId, out var entry) || entry == null)
                {
                    entry = new DebugQuestEntry { questId = qId };
                }

                var qState = runState.GetOrCreateQuestState(qId);
                int totalSteps = qDef.steps != null ? qDef.steps.Count : 0;

                // Executa ações disparadas pelo checkbox no Inspector
                if (entry.resetQuest)
                {
                    entry.resetQuest = false;
                    if (qState != null)
                    {
                        qState.currentStepIndex = 0;
                        qState.isCompleted = false;
                        qState.isFailed = false;
                    }
                    Debug.Log($"[RunInspectorDebug] Quest '{qId}' resetada para etapa 1.");
                }

                if (entry.completeNow)
                {
                    entry.completeNow = false;
                    if (qState != null && !qState.isCompleted)
                    {
                        qState.currentStepIndex = totalSteps;
                        qState.isCompleted = true;
                        qState.isFailed = false;

                        string perkId = qDef.GetRewardPerkId();
                        if (!string.IsNullOrEmpty(perkId))
                        {
                            int dur = 0;
                            if (catalog.Perks != null && catalog.Perks.TryGetValue(perkId, out var pDef) && pDef != null)
                                dur = pDef.durationMonths;
                            runState.GrantPerk(perkId, dur, catalog.Perks);
                        }

                        string actionId = qDef.GetRewardActionId();
                        if (!string.IsNullOrEmpty(actionId))
                        {
                            runState.UnlockAction(actionId);
                        }

                        onStatsModified?.Invoke();
                        Debug.Log($"[RunInspectorDebug] Quest '{qId}' concluída manualmente (Perk='{perkId}', Action='{actionId}').");
                    }
                }

                if (entry.queueNextStepCard)
                {
                    entry.queueNextStepCard = false;
                    if (qState != null && !qState.isCompleted && !qState.isFailed &&
                        qDef.steps != null && qState.currentStepIndex < qDef.steps.Count)
                    {
                        var step = qDef.steps[qState.currentStepIndex];
                        string nextId = step?.GetTriggerCardId();
                        if (!string.IsNullOrEmpty(nextId) && deckState != null)
                        {
                            deckState.MoveToPriorityTop(nextId, forceRestore: true);
                            Debug.Log($"[RunInspectorDebug] Carta '{nextId}' da quest '{qId}' (etapa {qState.currentStepIndex + 1}/{totalSteps}) colocada no topo da fila prioritária.");
                        }
                    }
                }

                // Atualiza campos de leitura
                entry.questId = qId;
                entry.title = string.IsNullOrEmpty(qDef.title) ? qId : qDef.title;

                if (qState == null)
                {
                    entry.status = "Indisponível";
                    entry.nextCardId = string.Empty;
                    entry.expectedChoice = string.Empty;
                }
                else if (qState.isCompleted)
                {
                    entry.status = $"Concluída ({totalSteps}/{totalSteps})";
                    entry.nextCardId = "-";
                    entry.expectedChoice = "-";
                }
                else if (qState.isFailed)
                {
                    entry.status = $"Falhada (etapa {qState.currentStepIndex + 1}/{totalSteps})";
                    entry.nextCardId = "-";
                    entry.expectedChoice = "-";
                }
                else if (qDef.steps != null && qState.currentStepIndex < qDef.steps.Count)
                {
                    var step = qDef.steps[qState.currentStepIndex];
                    entry.status = $"Etapa {qState.currentStepIndex + 1}/{totalSteps}";
                    entry.nextCardId = step != null ? step.GetTriggerCardId() : string.Empty;
                    entry.expectedChoice = step == null ? "-" :
                        step.requiredChoiceIndex == 0 ? "Aceitar (0)" :
                        step.requiredChoiceIndex == 1 ? "Recusar (1)" : "Qualquer (-1)";
                }
                else
                {
                    entry.status = $"Etapa {qState.currentStepIndex}/{totalSteps}";
                    entry.nextCardId = string.Empty;
                    entry.expectedChoice = "-";
                }

                string rPerk = qDef.GetRewardPerkId();
                string rAct = qDef.GetRewardActionId();
                entry.reward = !string.IsNullOrEmpty(rPerk) ? $"Perk: {rPerk}"
                             : !string.IsNullOrEmpty(rAct) ? $"Consumível: {rAct}"
                             : "-";

                ordered.Add(entry);
            }

            quests = ordered;
        }

        private void UpdateDeckDebug(RunStateMachine stateMachine, RunCatalog catalog)
        {
            if (stateMachine?.DeckState == null || stateMachine.RunState == null || deck == null)
                return;

            var deckState = stateMachine.DeckState;
            var runState = stateMachine.RunState;

            // Ação A: Arrastar asset CardDefinition e marcar checkbox para mover ao topo
            if (deck.moveSelectedCardToTop)
            {
                deck.moveSelectedCardToTop = false;
                if (deck.cardToMoveToTop != null && !string.IsNullOrEmpty(deck.cardToMoveToTop.id))
                {
                    deckState.MoveToPriorityTop(deck.cardToMoveToTop.id, forceRestore: true);
                    Debug.Log($"[RunInspectorDebug] Proposta '{deck.cardToMoveToTop.id}' ({deck.cardToMoveToTop.title}) movida para o topo da fila prioritária.");
                }
            }

            // Ação B: Marcar 'moveToTop' em uma linha da lista de propostas disponíveis
            if (deck.availableProposals != null)
            {
                for (int i = 0; i < deck.availableProposals.Count; i++)
                {
                    var entry = deck.availableProposals[i];
                    if (entry != null && entry.moveToTop && !string.IsNullOrEmpty(entry.cardId))
                    {
                        entry.moveToTop = false;
                        deckState.MoveToPriorityTop(entry.cardId, forceRestore: true);
                        Debug.Log($"[RunInspectorDebug] Proposta '{entry.cardId}' ({entry.title}) movida para o topo da fila prioritária.");
                    }
                }
            }

            // Ação C: Sincronização bidirecional de priorityQueue com deckState.priorityDrawPile
            if (!ListsEqualOrdinal(deckState.priorityDrawPile, _lastKnownPriorityPile))
            {
                // O jogo alterou a fila prioritária: atualiza o Inspector
                deck.priorityQueue = new List<string>(deckState.priorityDrawPile);
                _lastKnownPriorityPile = new List<string>(deckState.priorityDrawPile);
            }
            else if (enableInspectorTwoWaySync && !ListsEqualOrdinal(deck.priorityQueue, _lastKnownPriorityPile))
            {
                // O desenvolvedor reordenou/editou a fila prioritária no Inspector: aplica no jogo
                var deduped = new List<string>();
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (deck.priorityQueue != null)
                {
                    for (int i = 0; i < deck.priorityQueue.Count; i++)
                    {
                        string id = deck.priorityQueue[i];
                        if (string.IsNullOrWhiteSpace(id)) continue;
                        string trimmed = id.Trim();
                        if (seenIds.Add(trimmed))
                        {
                            deduped.Add(trimmed);
                        }
                    }
                }

                deckState.priorityDrawPile.Clear();
                deckState.priorityDrawPile.AddRange(deduped);
                for (int i = 0; i < deduped.Count; i++)
                {
                    string id = deduped[i];
                    deckState.drawPile.RemoveAll(c => string.Equals(c, id, StringComparison.OrdinalIgnoreCase));
                    deckState.discardPile.RemoveAll(c => string.Equals(c, id, StringComparison.OrdinalIgnoreCase));
                    deckState.removedCardIds.RemoveAll(c => string.Equals(c, id, StringComparison.OrdinalIgnoreCase));
                }

                deck.priorityQueue = new List<string>(deckState.priorityDrawPile);
                _lastKnownPriorityPile = new List<string>(deckState.priorityDrawPile);
            }

            // Contadores das pilhas
            deck.priorityCount = deckState.priorityDrawPile.Count;
            deck.drawPileCount = deckState.drawPile.Count;
            deck.discardPileCount = deckState.discardPile.Count;

            // Atualiza lista de propostas disponíveis preservando foldouts
            var existingById = new Dictionary<string, DebugDeckProposalEntry>(StringComparer.OrdinalIgnoreCase);
            if (deck.availableProposals != null)
            {
                for (int i = 0; i < deck.availableProposals.Count; i++)
                {
                    var e = deck.availableProposals[i];
                    if (e != null && !string.IsNullOrEmpty(e.cardId))
                        existingById[e.cardId] = e;
                }
            }

            var pickerSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var priorityPickerEntries = new List<(CardDefinition card, string title, string label)>();
            var drawPickerEntries = new List<(CardDefinition card, string title, string label)>();

            bool IsCardEligibleNow(CardDefinition cardDef)
            {
                if (cardDef == null) return false;
                string cardNpc = cardDef.GetNpcId();
                bool npcOk = string.IsNullOrEmpty(cardNpc) || runState.IsNpcAvailable(cardNpc);
                return npcOk && cardDef.AreConditionsMet(
                    runState.stats,
                    runState.calendar.currentMonthIndex,
                    runState.activePerkIds,
                    runState.politicalAxis,
                    id => runState.GetNpcRelation(id),
                    id => runState.GetQuestState(id));
            }

            void TryAddPickerEntry(string cardId, string prefix, List<(CardDefinition card, string title, string label)> target)
            {
                if (string.IsNullOrEmpty(cardId) || !pickerSeen.Add(cardId))
                    return;

                if (catalog?.Cards == null || !catalog.Cards.TryGetValue(cardId, out var cardDef) || cardDef == null)
                    return;

                if (cardDef.isTutorial)
                    return;

                string title = !string.IsNullOrEmpty(cardDef.title) ? cardDef.title : cardId;
                bool isEligibleNow = IsCardEligibleNow(cardDef);
                string ineligibleSuffix = isEligibleNow ? string.Empty : " [Inelegível]";
                string label = $"{prefix}{title} ({cardId}){ineligibleSuffix}".Replace('/', '-');
                target.Add((cardDef, title, label));
            }

            for (int i = 0; i < deckState.priorityDrawPile.Count; i++)
            {
                TryAddPickerEntry(deckState.priorityDrawPile[i], $"[TOPO #{i + 1}] ", priorityPickerEntries);
            }

            for (int i = 0; i < deckState.drawPile.Count; i++)
            {
                TryAddPickerEntry(deckState.drawPile[i], string.Empty, drawPickerEntries);
            }

            drawPickerEntries.Sort((a, b) => string.Compare(a.title, b.title, StringComparison.OrdinalIgnoreCase));

            deck.selectablePoolCards.Clear();
            deck.selectablePoolLabels.Clear();
            for (int i = 0; i < priorityPickerEntries.Count; i++)
            {
                deck.selectablePoolCards.Add(priorityPickerEntries[i].card);
                deck.selectablePoolLabels.Add(priorityPickerEntries[i].label);
            }
            for (int i = 0; i < drawPickerEntries.Count; i++)
            {
                deck.selectablePoolCards.Add(drawPickerEntries[i].card);
                deck.selectablePoolLabels.Add(drawPickerEntries[i].label);
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ordered = new List<DebugDeckProposalEntry>();
            string filter = deck.searchFilter?.Trim() ?? string.Empty;
            bool hasFilter = filter.Length > 0;

            void TryAddProposal(string cardId, string pileLabel)
            {
                if (string.IsNullOrEmpty(cardId) || !seen.Add(cardId))
                    return;

                CardDefinition cardDef = null;
                if (catalog?.Cards != null)
                {
                    catalog.Cards.TryGetValue(cardId, out cardDef);
                }

                string title = cardDef != null && !string.IsNullOrEmpty(cardDef.title) ? cardDef.title : cardId;
                string npcName = cardDef != null
                    ? (cardDef.npc != null ? cardDef.npc.name : cardDef.GetNpcId())
                    : string.Empty;

                if (hasFilter)
                {
                    bool matchesId = cardId.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesTitle = title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesNpc = !string.IsNullOrEmpty(npcName) && npcName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchesId && !matchesTitle && !matchesNpc)
                        return;
                }

                bool isEligibleNow = IsCardEligibleNow(cardDef);

                if (!existingById.TryGetValue(cardId, out var entry) || entry == null)
                {
                    entry = new DebugDeckProposalEntry();
                }

                entry.cardId = cardId;
                entry.title = title;
                entry.pile = pileLabel;
                entry.isEligibleNow = isEligibleNow;
                entry.moveToTop = false;
                entry.summary = $"[{pileLabel}] {title} ({cardId}) {(isEligibleNow ? string.Empty : "[INELEGÍVEL AGORA]")}".Trim();

                ordered.Add(entry);
            }

            for (int i = 0; i < deckState.priorityDrawPile.Count; i++)
            {
                TryAddProposal(deckState.priorityDrawPile[i], $"TOPO #{i + 1}");
            }

            for (int i = 0; i < deckState.drawPile.Count; i++)
            {
                TryAddProposal(deckState.drawPile[i], "Baralho");
            }

            if (deck.includeDiscardAndCatalog)
            {
                for (int i = 0; i < deckState.discardPile.Count; i++)
                {
                    TryAddProposal(deckState.discardPile[i], "Descarte");
                }

                if (catalog?.Cards != null)
                {
                    foreach (var kvp in catalog.Cards)
                    {
                        TryAddProposal(kvp.Key, "Catálogo");
                    }
                }
            }

            deck.availableProposals = ordered;
        }

        private static bool ListsEqualOrdinal(List<string> a, List<string> b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }
    }

    [Serializable]
    public class DebugStatsInspector
    {
        [Tooltip("Impacto ambiental/climático (0 a 100).")]
        [Range(0, 100)] public int climaticChanges = 50;

        [Tooltip("Relações com nações externas (0 a 100).")]
        [Range(0, 100)] public int internationalRelations = 50;

        [Tooltip("Aprovação da população (0 a 100).")]
        [Range(0, 100)] public int popularApproval = 50;

        [Tooltip("Saúde econômica e fundos (0 a 100).")]
        [Range(0, 100)] public int economy = 50;

        [Tooltip("Nível de corrupção do governo (0 a 100).")]
        [Range(0, 100)] public int corruption = 0;

        [Header("Eixo Político")]
        [Tooltip("Eixo Econômico: -10 (Esquerda) a +10 (Direita).")]
        [Range(-10, 10)] public int politicalEconomicX = 0;

        [Tooltip("Eixo Social/Governança: -10 (Libertário) a +10 (Autoritário).")]
        [Range(-10, 10)] public int politicalSocialY = 0;

        public string politicalQuadrant = "Centro";
        public bool isPoliticalLocked = false;
    }

    [Serializable]
    public class DebugCalendarInspector
    {
        [Header("Controles de Tempo")]
        [Tooltip("Mês atual do mandato (1 a 48). Altere este slider para navegar livremente pelos meses.")]
        [Range(1, 48)]
        public int currentMonthIndex = 1;

        [Tooltip("Ano de início do mandato.")]
        public int startYear = 2026;

        [Tooltip("Total de meses do mandato (padrão: 48).")]
        public int totalMonths = 48;

        [Header("Dados Calculados da Data")]
        [Tooltip("Data formatada (MM/AAAA) exibida no monitor e calendários.")]
        public string displayDate = "01/2026";
        public string monthName = "Janeiro";
        public int monthInYear = 1;
        public int year = 2026;
        public int remainingMonths = 48;
        public bool isLastMonth = false;
        public bool isTermCompleted = false;
    }

    [Serializable]
    public class DebugCardInspector
    {
        public bool hasActiveCard = false;
        public string cardId = string.Empty;
        public string title = string.Empty;
        public string npcName = string.Empty;
        public string npcId = string.Empty;
        public string category = string.Empty;
        public string leftChoiceLabel = string.Empty;
        public string rightChoiceLabel = string.Empty;
        public bool isTutorial = false;
        public bool isRoutineCard = false;
        [TextArea(2, 5)] public string description = string.Empty;
    }

    [Serializable]
    public class DebugInvestmentEntry
    {
        public string investmentId = string.Empty;
        public string title = string.Empty;
        public int remainingMonths = 0;
        public int totalMonths = 0;
        public string progress = string.Empty;
        public string costPerMonth = string.Empty;
        public bool isCancelled = false;
        public bool isCompleted = false;
    }

    [Serializable]
    public class DebugPerkEntry
    {
        public string perkId = string.Empty;
        public string title = string.Empty;
        public string duration = string.Empty;
        public int remainingMonths = 0;
        public int timesUsed = 0;
        public string monthlyDeltas = string.Empty;
    }

    [Serializable]
    public class DebugActiveEventEntry
    {
        public string eventId = string.Empty;
        public int remainingMonths = 0;
    }

    [Serializable]
    public class DebugEventsAndWarInspector
    {
        [Header("Eventos")]
        public string scheduledNextEventId = string.Empty;
        public string scheduledEventsByMonthSummary = string.Empty;
        public List<DebugActiveEventEntry> activeEvents = new List<DebugActiveEventEntry>();

        [Header("Guerra")]
        public bool isWarActive = false;
        public string warLevel = "None";
        public string targetCountryId = string.Empty;
        [Range(0, 100)] public int warProgress = 50;
        public int monthsInWar = 0;
        public string warOutcome = "None";
        public int warTechnology = 0;
        public int warTroops = 0;
        public bool investedThisMonth = false;
        public string pendingWarLevel = "None";
        public string pendingWarTargetId = string.Empty;

        [Header("Campanha Eleitoral (2029)")]
        public bool isElectionActive = false;
        public bool isConversionUnlocked = false;
        public int campaignFunds = 0;
        public int electionVisibleScore = 0;
        public string electionRivalNpcId = string.Empty;
        public bool debateCompleted = false;
        public int debatePerformanceHidden = 0;
        public string electionOutcome = "None";
        public int electionFinalScore = 0;
    }

    [Serializable]
    public class DebugNpcEntry
    {
        public string npcId = string.Empty;
        public string npcName = string.Empty;
        [Range(-100, 100)] public int relationScore = 0;
        public bool isMet = false;
        public int interactions = 0;
        public int suspendedMonths = 0;
        public bool isDead = false;
        public bool isRemoved = false;
    }

    [Serializable]
    public class DebugRunOverviewInspector
    {
        public string currentPhase = "PreparingRun";
        public string interactionContext = "DeskOverview";
        public string terminationStatus = "Ongoing";
        public string terminationReason = string.Empty;
        public int seed = 0;
        public string activeCharacterId = string.Empty;
        public bool preventStatLossThisMonth = false;
        public bool isPlayerHandRaised = false;
        public bool isAwaitingSpaceForNextNpc = false;
        public int pastDecisionsCount = 0;
        public string lastDecisionSummary = string.Empty;
    }

    [Serializable]
    public class DebugQuestEntry
    {
        public string questId = string.Empty;
        public string title = string.Empty;
        public string status = string.Empty;
        public string nextCardId = string.Empty;
        public string expectedChoice = string.Empty;
        public string reward = string.Empty;

        [Header("Ações Rápidas (marque em Play Mode)")]
        [Tooltip("Coloca a carta da etapa atual no topo da fila prioritária para aparecer na próxima compra.")]
        public bool queueNextStepCard = false;
        [Tooltip("Conclui a quest imediatamente e concede o Perk ou Consumível de recompensa.")]
        public bool completeNow = false;
        [Tooltip("Reseta o progresso da quest (volta para etapa 1, limpa concluída/falhada).")]
        public bool resetQuest = false;
    }

    public sealed class AvailableDeckCardPickerAttribute : PropertyAttribute { }

    [Serializable]
    public class DebugDeckInspector
    {
        [Header("Mover Proposta Específica para o Topo")]
        [AvailableDeckCardPicker]
        [Tooltip("Selecione uma proposta disponível no baralho atual e marque 'Move Selected Card To Top' para colocá-la como próxima proposta.")]
        public CardDefinition cardToMoveToTop;
        public bool moveSelectedCardToTop = false;
        [HideInInspector] public List<CardDefinition> selectablePoolCards = new List<CardDefinition>();
        [HideInInspector] public List<string> selectablePoolLabels = new List<string>();

        [Header("Fila Prioritária (Ordem Exata — Arraste para Reordenar)")]
        [Tooltip("Cartas aqui são sorteadas em ordem exata (índice 0 primeiro), desde que elegíveis. Você pode reordenar os itens no Inspector em Play Mode.")]
        public List<string> priorityQueue = new List<string>();

        [Header("Propostas Disponíveis (Marque 'Move To Top' na desejada)")]
        [Tooltip("Filtro opcional por ID, título ou NPC (ex: 'Solar', 'Eolica', 'Fabrica', 'Nuclear').")]
        public string searchFilter = string.Empty;
        [Tooltip("Se marcado, também lista cartas já descartadas e cartas fora do baralho inicial (catálogo).")]
        public bool includeDiscardAndCatalog = false;
        public int priorityCount = 0;
        public int drawPileCount = 0;
        public int discardPileCount = 0;
        public List<DebugDeckProposalEntry> availableProposals = new List<DebugDeckProposalEntry>();
    }

    [Serializable]
    public class DebugDeckProposalEntry
    {
        public string summary = string.Empty;
        public string cardId = string.Empty;
        public string title = string.Empty;
        public string pile = string.Empty;
        public bool isEligibleNow = true;
        [Tooltip("Marque em Play Mode para mover esta proposta imediatamente para o topo da fila prioritária (#1).")]
        public bool moveToTop = false;
    }
}
