using System;
using System.Collections.Generic;
using Mandato.Core;

namespace Mandato.Run
{
    [Serializable]
    public struct NpcStateEntry
    {
        public string key;
        public NpcRunState value;

        public NpcStateEntry(string key, NpcRunState value)
        {
            this.key = key;
            this.value = value;
        }
    }

    [Serializable]
    public struct QuestStateEntry
    {
        public string key;
        public QuestRunState value;

        public QuestStateEntry(string key, QuestRunState value)
        {
            this.key = key;
            this.value = value;
        }
    }

    [Serializable]
    public struct ActionCooldownEntry
    {
        public string key;
        public int value;

        public ActionCooldownEntry(string key, int value)
        {
            this.key = key;
            this.value = value;
        }
    }

    [Serializable]
    public class DeckSaveData
    {
        public List<string> priorityDrawPile = new List<string>();
        public List<string> drawPile = new List<string>();
        public List<string> discardPile = new List<string>();
        public List<string> removedCardIds = new List<string>();

        public DeckSaveData() { }

        public DeckSaveData(DeckState deckState)
        {
            if (deckState == null) return;
            priorityDrawPile = new List<string>(deckState.priorityDrawPile);
            drawPile = new List<string>(deckState.drawPile);
            discardPile = new List<string>(deckState.discardPile);
            removedCardIds = new List<string>(deckState.removedCardIds);
        }

        public void ApplyTo(DeckState deckState)
        {
            if (deckState == null) return;
            deckState.priorityDrawPile = new List<string>(priorityDrawPile ?? new List<string>());
            deckState.drawPile = new List<string>(drawPile ?? new List<string>());
            deckState.discardPile = new List<string>(discardPile ?? new List<string>());
            deckState.removedCardIds = new List<string>(removedCardIds ?? new List<string>());
        }
    }

    [Serializable]
    public class RunSaveData
    {
        public int schemaVersion = 2;
        public int seed;
        public StatBlock stats = new StatBlock();
        public PoliticalAxis politicalAxis = new PoliticalAxis();
        public RunCalendar calendar = new RunCalendar();
        public RunTermination termination = RunTermination.Ongoing;

        public List<string> activePerkIds = new List<string>();
        public List<string> decisionHistory = new List<string>();
        public List<MonthDecisionRecord> pastDecisions = new List<MonthDecisionRecord>();
        public List<StatHistoryPoint> statHistory = new List<StatHistoryPoint>();
        public List<ActiveEventState> activeEvents = new List<ActiveEventState>();
        public List<ActivePerkState> activePerks = new List<ActivePerkState>();
        public List<string> unlockedActionIds = new List<string>();
        public List<string> consumedSingleUseActions = new List<string>();
        public string activeCharacterId = string.Empty;

        public List<NpcStateEntry> npcStates = new List<NpcStateEntry>();
        public List<QuestStateEntry> questStates = new List<QuestStateEntry>();
        public List<ActionCooldownEntry> actionCooldowns = new List<ActionCooldownEntry>();
        public List<ActionCooldownEntry> actionCharges = new List<ActionCooldownEntry>();

        public DeckSaveData deck = new DeckSaveData();

        /// <summary>Evento interativo agendado para o próximo turno. Vazio = nenhum.</summary>
        public string scheduledEventId = string.Empty;

        /// <summary>Eventos agendados por mês do calendário.</summary>
        public List<ScheduledMonthEventEntry> scheduledEventsByMonth = new List<ScheduledMonthEventEntry>();

        /// <summary>Investimentos a Longo Prazo ativos no momento do save.</summary>
        public List<ActiveInvestmentState> activeInvestments = new List<ActiveInvestmentState>();

        /// <summary>
        /// Estado do Evento de Guerra. Saves antigos (sem este campo) carregam com guerra inativa,
        /// pois o JsonUtility preserva o valor padrão do inicializador.
        /// </summary>
        public WarState war = new WarState();

        /// <summary>
        /// Estado da Campanha Eleitoral de 2029. Saves antigos carregam com campanha inativa.
        /// </summary>
        public ElectionState election = new ElectionState();

        public int freezeMonthsRemaining = 0;
        public int preventPopularityLossMonthsRemaining = 0;
        public StatBlock monthlyStatDeltas = new StatBlock(0, 0, 0, 0, 0);
        public bool hasLastDecisionStats = false;
        public StatBlock lastDecisionStatsBefore = new StatBlock();

        public RunSaveData() { }

        public static RunSaveData FromRuntime(RunState runState, DeckState deckState)
        {
            if (runState == null) return null;

            var save = new RunSaveData
            {
                schemaVersion = 2,
                seed = runState.seed,
                stats = runState.stats != null ? runState.stats.Clone() : new StatBlock(),
                politicalAxis = runState.politicalAxis != null
                    ? new PoliticalAxis(runState.politicalAxis.x, runState.politicalAxis.y, runState.politicalAxis.isLocked)
                    : new PoliticalAxis(),
                calendar = runState.calendar != null
                    ? new RunCalendar(runState.calendar.currentMonthIndex, runState.calendar.startYear, runState.calendar.totalMonths)
                    : new RunCalendar(),
                termination = runState.termination,
                activePerkIds = new List<string>(runState.activePerkIds ?? new List<string>()),
                decisionHistory = new List<string>(runState.decisionHistory ?? new List<string>()),
                pastDecisions = new List<MonthDecisionRecord>(runState.pastDecisions ?? new List<MonthDecisionRecord>()),
                statHistory = new List<StatHistoryPoint>(runState.statHistory ?? new List<StatHistoryPoint>()),
                activeEvents = new List<ActiveEventState>(runState.activeEvents ?? new List<ActiveEventState>()),
                activePerks = new List<ActivePerkState>(runState.activePerks ?? new List<ActivePerkState>()),
                unlockedActionIds = new List<string>(runState.unlockedActionIds ?? new List<string>()),
                consumedSingleUseActions = new List<string>(runState.consumedSingleUseActions ?? new List<string>()),
                activeCharacterId = runState.activeCharacterId ?? string.Empty,
                scheduledEventId = runState.scheduledEventId ?? string.Empty,
                deck = new DeckSaveData(deckState),
                activeInvestments = new List<ActiveInvestmentState>(runState.activeInvestments ?? new List<ActiveInvestmentState>()),
                war = runState.war != null ? runState.war.Clone() : new WarState(),
                election = runState.election != null ? runState.election.Clone() : new ElectionState(),
                freezeMonthsRemaining = runState.freezeMonthsRemaining,
                preventPopularityLossMonthsRemaining = runState.preventPopularityLossMonthsRemaining,
                monthlyStatDeltas = runState.monthlyStatDeltas != null ? runState.monthlyStatDeltas.Clone() : new StatBlock(0, 0, 0, 0, 0),
                hasLastDecisionStats = runState.hasLastDecisionStats,
                lastDecisionStatsBefore = runState.lastDecisionStatsBefore != null ? runState.lastDecisionStatsBefore.Clone() : new StatBlock()
            };

            if (runState.npcStates != null)
            {
                foreach (var kvp in runState.npcStates)
                {
                    save.npcStates.Add(new NpcStateEntry(kvp.Key, kvp.Value));
                }
            }

            if (runState.questStates != null)
            {
                foreach (var kvp in runState.questStates)
                {
                    save.questStates.Add(new QuestStateEntry(kvp.Key, kvp.Value));
                }
            }

            if (runState.actionCooldowns != null)
            {
                foreach (var kvp in runState.actionCooldowns)
                {
                    save.actionCooldowns.Add(new ActionCooldownEntry(kvp.Key, kvp.Value));
                }
            }

            if (runState.actionCharges != null)
            {
                foreach (var kvp in runState.actionCharges)
                {
                    save.actionCharges.Add(new ActionCooldownEntry(kvp.Key, kvp.Value));
                }
            }

            if (runState.scheduledEventsByMonth != null)
            {
                foreach (var kvp in runState.scheduledEventsByMonth)
                {
                    save.scheduledEventsByMonth.Add(new ScheduledMonthEventEntry(kvp.Key, kvp.Value));
                }
            }

            return save;
        }

        public void ApplyToRuntime(RunState runState, DeckState deckState)
        {
            if (runState == null) return;

            runState.seed = seed;
            runState.stats = stats != null ? stats.Clone() : new StatBlock();
            runState.politicalAxis = politicalAxis != null
                ? new PoliticalAxis(politicalAxis.x, politicalAxis.y, politicalAxis.isLocked)
                : new PoliticalAxis();
            runState.calendar = calendar != null
                ? new RunCalendar(calendar.currentMonthIndex, calendar.startYear, calendar.totalMonths)
                : new RunCalendar();
            runState.termination = termination;

            runState.activePerkIds = new List<string>(activePerkIds ?? new List<string>());
            runState.decisionHistory = new List<string>(decisionHistory ?? new List<string>());
            runState.pastDecisions = new List<MonthDecisionRecord>(pastDecisions ?? new List<MonthDecisionRecord>());
            runState.statHistory = new List<StatHistoryPoint>(statHistory ?? new List<StatHistoryPoint>());
            runState.activeEvents = new List<ActiveEventState>(activeEvents ?? new List<ActiveEventState>());
            runState.activePerks = new List<ActivePerkState>(activePerks ?? new List<ActivePerkState>());
            runState.unlockedActionIds = new List<string>(unlockedActionIds ?? new List<string>());
            runState.consumedSingleUseActions = new List<string>(consumedSingleUseActions ?? new List<string>());
            runState.activeCharacterId = activeCharacterId ?? string.Empty;
            runState.scheduledEventId = scheduledEventId ?? string.Empty;

            runState.npcStates.Clear();
            if (npcStates != null)
            {
                foreach (var entry in npcStates)
                {
                    if (!string.IsNullOrEmpty(entry.key) && entry.value != null)
                    {
                        runState.npcStates[entry.key] = entry.value;
                    }
                }
            }

            runState.questStates.Clear();
            if (questStates != null)
            {
                foreach (var entry in questStates)
                {
                    if (!string.IsNullOrEmpty(entry.key) && entry.value != null)
                    {
                        runState.questStates[entry.key] = entry.value;
                    }
                }
            }

            runState.actionCooldowns.Clear();
            if (actionCooldowns != null)
            {
                foreach (var entry in actionCooldowns)
                {
                    if (!string.IsNullOrEmpty(entry.key))
                    {
                        runState.actionCooldowns[entry.key] = entry.value;
                    }
                }
            }

            runState.actionCharges.Clear();
            if (actionCharges != null)
            {
                foreach (var entry in actionCharges)
                {
                    if (!string.IsNullOrEmpty(entry.key))
                    {
                        runState.actionCharges[entry.key] = entry.value;
                    }
                }
            }

            runState.RefreshMaxStatBonuses();

            runState.scheduledEventsByMonth.Clear();
            if (scheduledEventsByMonth != null)
            {
                foreach (var entry in scheduledEventsByMonth)
                {
                    if (entry.monthIndex >= 1 && !string.IsNullOrEmpty(entry.eventId))
                    {
                        runState.scheduledEventsByMonth[entry.monthIndex] = entry.eventId;
                    }
                }
            }

            runState.activeInvestments = new List<ActiveInvestmentState>(
                activeInvestments ?? new List<ActiveInvestmentState>());

            runState.war = war != null ? war.Clone() : new WarState();
            runState.election = election != null ? election.Clone() : new ElectionState();
            runState.freezeMonthsRemaining = freezeMonthsRemaining;
            runState.preventPopularityLossMonthsRemaining = preventPopularityLossMonthsRemaining;
            runState.monthlyStatDeltas = monthlyStatDeltas != null ? monthlyStatDeltas.Clone() : new StatBlock(0, 0, 0, 0, 0);
            runState.hasLastDecisionStats = hasLastDecisionStats;
            runState.lastDecisionStatsBefore = lastDecisionStatsBefore != null ? lastDecisionStatsBefore.Clone() : new StatBlock();

            deck?.ApplyTo(deckState);
        }
    }

    [Serializable]
    public struct ScheduledMonthEventEntry
    {
        public int monthIndex;
        public string eventId;

        public ScheduledMonthEventEntry(int monthIndex, string eventId)
        {
            this.monthIndex = monthIndex;
            this.eventId = eventId;
        }
    }
}
