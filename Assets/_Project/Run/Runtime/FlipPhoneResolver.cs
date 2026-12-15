using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;

namespace Mandato.Run
{
    [Serializable]
    public class FlipPhoneUseReport
    {
        public bool success;
        public string failReason = string.Empty;
        public string actionId = string.Empty;
        public string actionDisplayName = string.Empty;

        public StatBlock statsBefore;
        public StatBlock statsAfter;
        public StatBlock impactsApplied = new StatBlock(0, 0, 0, 0, 0);

        public int deltaPoliticalX = 0;
        public int deltaPoliticalY = 0;

        public List<string> injectedCardIds = new List<string>();
        public List<string> removedCardIds = new List<string>();
        public List<string> removedNpcIds = new List<string>();
        public List<string> suspendedNpcIds = new List<string>();
        public List<string> grantedPerkIds = new List<string>();
        public List<string> triggeredEventIds = new List<string>();

        public bool dismissedCurrentProposal = false;
        public bool revealedMonthImpacts = false;
        public bool preventedStatLoss = false;
        public bool preventedCorruptionChange = false;
        public bool undidLastDecisionStats = false;
        public int skippedFrozenMonths = 0;
        public int preventedPopularityLossMonths = 0;

        /// <summary>Nível da guerra declarada por esta ação (TriggerWar ou assassinato de líder estrangeiro).</summary>
        public WarLevel startedWarLevel = WarLevel.None;
        public RunTermination resultingTermination;
    }

    public static class FlipPhoneResolver
    {
        public static bool IsActionApplicable(FlipPhoneActionDefinition action, bool hasActiveCard, bool hasDeck, string contextNpcId = null)
        {
            if (action == null || action.effects == null || action.effects.Count == 0) return true;

            bool hasAtLeastOneExecutableEffect = false;
            foreach (var effect in action.effects)
            {
                if (effect == null) continue;
                string targetId = effect.GetTargetId();
                bool hasTarget = !string.IsNullOrEmpty(targetId) || hasActiveCard || !string.IsNullOrEmpty(contextNpcId);

                switch (effect.effectType)
                {
                    case FlipPhoneEffectType.DismissCurrentProposal:
                        if (hasActiveCard) hasAtLeastOneExecutableEffect = true;
                        break;
                    case FlipPhoneEffectType.InjectCard:
                    case FlipPhoneEffectType.RemoveCard:
                        if (hasDeck) hasAtLeastOneExecutableEffect = true;
                        break;
                    case FlipPhoneEffectType.RemoveNpcFromGame:
                    case FlipPhoneEffectType.SuspendNpc:
                    case FlipPhoneEffectType.ModifyNpcRelation:
                        if (hasTarget) hasAtLeastOneExecutableEffect = true;
                        break;
                    default:
                        // Efeitos de stats, política, perks, etc. são sempre executáveis
                        hasAtLeastOneExecutableEffect = true;
                        break;
                }
            }
            return hasAtLeastOneExecutableEffect;
        }

        public static FlipPhoneUseReport ResolveUse(
            RunState runState,
            DeckState deckState,
            FlipPhoneActionDefinition action,
            IReadOnlyDictionary<string, CardDefinition> catalog = null,
            CardDefinition currentCard = null,
            IReadOnlyDictionary<string, PerkDefinition> perkCatalog = null,
            IReadOnlyDictionary<string, NpcDefinition> npcCatalog = null,
            string contextNpcId = null)
        {
            if (runState == null || action == null)
            {
                return new FlipPhoneUseReport { success = false, failReason = "RunState ou Ação nula." };
            }

            // 1. Verifica se a partida está em andamento
            if (!runState.termination.IsOngoing)
            {
                return new FlipPhoneUseReport { success = false, failReason = "A partida já está encerrada." };
            }

            // 2. Verifica se o NPC vinculado à ação está disponível (não foi preso, afastado ou morto)
            string linkedNpc = action.GetLinkedNpcId();
            if (!string.IsNullOrEmpty(linkedNpc) && !runState.IsNpcAvailable(linkedNpc))
            {
                return new FlipPhoneUseReport { success = false, failReason = "O contato vinculado está indisponível (preso, afastado ou falecido)." };
            }

            // 3. Verifica se está desbloqueada
            if (!runState.IsActionUnlocked(action.id) && !action.unlockByDefault)
            {
                return new FlipPhoneUseReport { success = false, failReason = "Ação não desbloqueada." };
            }

            // 4. Verifica se já foi consumida (SingleUse)
            if (action.cooldownType == FlipPhoneCooldownType.SingleUse && runState.IsActionConsumed(action.id))
            {
                return new FlipPhoneUseReport { success = false, failReason = "Ação de uso único já consumida." };
            }

            // 5. Verifica cooldown ativo
            if (runState.IsActionOnCooldown(action.id))
            {
                int remaining = runState.GetActionCooldown(action.id);
                return new FlipPhoneUseReport { success = false, failReason = $"Ação em recarga ({remaining} turno(s) restante(s))." };
            }

            // 6. Valida se a ação possui ao menos um efeito executável no contexto atual
            bool hasActiveCard = currentCard != null;
            bool hasDeck = deckState != null;
            if (!IsActionApplicable(action, hasActiveCard, hasDeck, contextNpcId))
            {
                string reason = !hasActiveCard
                    ? "Nenhuma proposta ativa para esta ação (só pode ser utilizada durante propostas no Gabinete)."
                    : "Esta ação não é aplicável no contexto atual.";
                return new FlipPhoneUseReport { success = false, failReason = reason };
            }

            // 7. Valida condições
            string activeNpcTarget = currentCard != null ? currentCard.GetNpcId() : (contextNpcId ?? string.Empty);
            if (!action.AreConditionsMet(runState.stats, runState.calendar.currentMonthIndex, runState.activePerkIds, runState.decisionHistory, activeNpcTarget, runState.GetNpcRelation))
            {
                return new FlipPhoneUseReport { success = false, failReason = "Condições da ação não atendidas." };
            }

            // 7b. Valida pré-requisitos de efeitos especiais (ex: Deepfake exige resposta anterior)
            if (action.effects != null)
            {
                foreach (var eff in action.effects)
                {
                    if (eff != null && eff.effectType == FlipPhoneEffectType.UndoLastDecisionStats && !runState.hasLastDecisionStats)
                    {
                        return new FlipPhoneUseReport { success = false, failReason = "Nenhuma resposta anterior para desfazer." };
                    }
                }
            }

            var report = new FlipPhoneUseReport
            {
                success = true,
                actionId = action.id,
                actionDisplayName = action.displayName,
                statsBefore = runState.stats.Clone()
            };

            // 8. Aplica cada efeito
            if (action.effects != null)
            {
                foreach (var effect in action.effects)
                {
                    if (effect == null) continue;

                    string effTargetId = effect.GetTargetId();

                    switch (effect.effectType)
                    {
                        case FlipPhoneEffectType.StatImpact:
                            if (effect.statImpacts != null)
                            {
                                var effectiveImpacts = effect.statImpacts.Clone();
                                float corruptionDiscount = GetConsumableCorruptionDiscount(runState, perkCatalog);
                                if (corruptionDiscount > 0f && effectiveImpacts.corruption > 0)
                                {
                                    effectiveImpacts.corruption = UnityEngine.Mathf.RoundToInt(effectiveImpacts.corruption * (1f - corruptionDiscount));
                                }

                                runState.ApplyStatImpacts(effectiveImpacts, false, perkCatalog);
                                report.impactsApplied.climaticChanges += effectiveImpacts.climaticChanges;
                                report.impactsApplied.economy += effectiveImpacts.economy;
                                report.impactsApplied.internationalRelations += effectiveImpacts.internationalRelations;
                                report.impactsApplied.popularApproval += effectiveImpacts.popularApproval;
                                report.impactsApplied.corruption += effectiveImpacts.corruption;
                            }
                            break;

                        case FlipPhoneEffectType.PoliticalImpact:
                            runState.ApplyPoliticalDelta(effect.deltaPoliticalX, effect.deltaPoliticalY);
                            report.deltaPoliticalX += effect.deltaPoliticalX;
                            report.deltaPoliticalY += effect.deltaPoliticalY;
                            break;

                        case FlipPhoneEffectType.InjectCard:
                            if (!string.IsNullOrEmpty(effTargetId) && deckState != null)
                            {
                                deckState.InjectCard(effTargetId, onTop: false);
                                report.injectedCardIds.Add(effTargetId);
                            }
                            break;

                        case FlipPhoneEffectType.RemoveCard:
                            if (!string.IsNullOrEmpty(effTargetId) && deckState != null)
                            {
                                deckState.RemoveCard(effTargetId);
                                report.removedCardIds.Add(effTargetId);
                            }
                            break;

                        case FlipPhoneEffectType.RemoveNpcFromGame:
                            string targetRemoveNpc = !string.IsNullOrEmpty(effTargetId)
                                ? effTargetId
                                : (currentCard != null ? currentCard.GetNpcId() : (contextNpcId ?? string.Empty));
                            if (!string.IsNullOrEmpty(targetRemoveNpc))
                            {
                                var npcState = runState.GetOrCreateNpcState(targetRemoveNpc);
                                if (npcState != null)
                                {
                                    npcState.relationScore = -100;
                                    npcState.isDead = true;
                                    npcState.isRemoved = true;
                                }

                                if (deckState != null && catalog != null)
                                {
                                    var removed = deckState.RemoveCardsByNpc(targetRemoveNpc, catalog);
                                    if (removed != null)
                                    {
                                        report.removedCardIds.AddRange(removed);
                                    }
                                }

                                report.removedNpcIds.Add(targetRemoveNpc);

                                // Assassinato de líder estrangeiro engatilha o Evento de Guerra
                                NpcDefinition removedNpcDef = null;
                                npcCatalog?.TryGetValue(targetRemoveNpc, out removedNpcDef);
                                if (removedNpcDef == null && currentCard != null && currentCard.npc != null &&
                                    string.Equals(currentCard.GetNpcId(), targetRemoveNpc, StringComparison.OrdinalIgnoreCase))
                                {
                                    removedNpcDef = currentCard.npc;
                                }

                                if (removedNpcDef != null && removedNpcDef.isForeignLeader &&
                                    WarRules.StartWar(runState, removedNpcDef.warLevelIfAssassinated, targetRemoveNpc))
                                {
                                    report.startedWarLevel = removedNpcDef.warLevelIfAssassinated;
                                }
                            }
                            break;

                        case FlipPhoneEffectType.SuspendNpc:
                            string targetSuspendNpc = !string.IsNullOrEmpty(effTargetId)
                                ? effTargetId
                                : (currentCard != null ? currentCard.GetNpcId() : (contextNpcId ?? string.Empty));
                            if (!string.IsNullOrEmpty(targetSuspendNpc))
                            {
                                var npcState = runState.GetOrCreateNpcState(targetSuspendNpc);
                                if (npcState != null)
                                {
                                    npcState.suspendedMonths = effect.duration > 0 ? effect.duration : 24;
                                }
                                report.suspendedNpcIds.Add(targetSuspendNpc);
                            }
                            break;

                        case FlipPhoneEffectType.ModifyNpcRelation:
                            string targetRelationNpc = !string.IsNullOrEmpty(effTargetId)
                                ? effTargetId
                                : (currentCard != null ? currentCard.GetNpcId() : (contextNpcId ?? string.Empty));
                            if (!string.IsNullOrEmpty(targetRelationNpc))
                            {
                                var npcState = runState.GetOrCreateNpcState(targetRelationNpc);
                                if (npcState != null)
                                {
                                    npcState.ModifyRelation(effect.deltaNpcRelation);

                                    // Aumento de relação desloca o eixo político na direção do NPC (1 ponto)
                                    if (effect.deltaNpcRelation > 0)
                                    {
                                        NpcDefinition npcDef = null;
                                        if (npcCatalog != null)
                                        {
                                            npcCatalog.TryGetValue(targetRelationNpc, out npcDef);
                                        }
                                        if (npcDef == null && currentCard != null && currentCard.npc != null &&
                                            string.Equals(currentCard.GetNpcId(), targetRelationNpc, StringComparison.OrdinalIgnoreCase))
                                        {
                                            npcDef = currentCard.npc;
                                        }

                                        if (npcDef != null)
                                        {
                                            var (pDx, pDy) = runState.MovePoliticalAxisTowards(
                                                npcDef.politicalBiasX,
                                                npcDef.politicalBiasY,
                                                PoliticalAxis.DefaultRelationStep
                                            );
                                            report.deltaPoliticalX += pDx;
                                            report.deltaPoliticalY += pDy;
                                        }
                                    }
                                }
                            }
                            break;

                        case FlipPhoneEffectType.PeekStatImpacts:
                            runState.isPreviewAttributesActive = true;
                            report.revealedMonthImpacts = true;
                            break;

                        case FlipPhoneEffectType.PreventStatLoss:
                            runState.preventStatLossThisMonth = true;
                            report.preventedStatLoss = true;
                            break;

                        case FlipPhoneEffectType.GrantPerk:
                            if (!string.IsNullOrEmpty(effTargetId))
                            {
                                int duration = effect.duration;
                                if (duration <= 0 && perkCatalog != null && perkCatalog.TryGetValue(effTargetId, out var pDef) && pDef != null)
                                {
                                    duration = pDef.durationMonths;
                                }
                                runState.GrantPerk(effTargetId, duration, perkCatalog);
                                report.grantedPerkIds.Add(effTargetId);
                            }
                            break;

                        case FlipPhoneEffectType.TriggerEvent:
                            if (!string.IsNullOrEmpty(effTargetId))
                            {
                                runState.TriggerEvent(effTargetId, effect.duration > 0 ? effect.duration : 3);
                                report.triggeredEventIds.Add(effTargetId);
                            }
                            break;

                        case FlipPhoneEffectType.TriggerWar:
                            if (WarRules.StartWar(runState, effect.warLevel, effTargetId))
                            {
                                report.startedWarLevel = effect.warLevel;
                            }
                            break;

                        case FlipPhoneEffectType.DismissCurrentProposal:
                            report.dismissedCurrentProposal = true;
                            break;

                        case FlipPhoneEffectType.PreventCorruptionChange:
                            runState.preventCorruptionChangeThisMonth = true;
                            report.preventedCorruptionChange = true;
                            break;

                        case FlipPhoneEffectType.UndoLastDecisionStats:
                            if (runState.hasLastDecisionStats && runState.lastDecisionStatsBefore != null)
                            {
                                runState.stats.climaticChanges = runState.lastDecisionStatsBefore.climaticChanges;
                                runState.stats.internationalRelations = runState.lastDecisionStatsBefore.internationalRelations;
                                runState.stats.popularApproval = runState.lastDecisionStatsBefore.popularApproval;
                                runState.stats.economy = runState.lastDecisionStatsBefore.economy;
                                runState.stats.corruption = runState.lastDecisionStatsBefore.corruption;
                                runState.hasLastDecisionStats = false;
                                report.undidLastDecisionStats = true;
                            }
                            break;

                        case FlipPhoneEffectType.SkipProposalsFreezeStats:
                            int freezeMonths = effect.duration > 0 ? effect.duration : 2;
                            runState.freezeMonthsRemaining = Math.Max(runState.freezeMonthsRemaining, freezeMonths);
                            report.skippedFrozenMonths = freezeMonths;
                            report.dismissedCurrentProposal = true;
                            break;

                        case FlipPhoneEffectType.PreventPopularityLoss:
                            int popMonths = effect.duration > 0 ? effect.duration : 2;
                            runState.preventPopularityLossMonthsRemaining = Math.Max(runState.preventPopularityLossMonthsRemaining, popMonths);
                            report.preventedPopularityLossMonths = popMonths;
                            break;
                    }
                }
            }

            // 8. Registra consumo / cooldown
            runState.RecordActionUsed(action.id, action.cooldownType, action.cooldownTurns);

            // 9. Resgate Emergencial e Término
            runState.CheckAndApplyEmergencyRescue(perkCatalog);
            runState.UpdateTermination();

            report.statsAfter = runState.stats.Clone();
            report.resultingTermination = runState.termination;

            return report;
        }

        public static float GetConsumableCorruptionDiscount(RunState runState, IReadOnlyDictionary<string, PerkDefinition> perkCatalog = null)
        {
            if (runState == null || runState.activePerkIds == null) return 0f;

            float maxDiscount = 0f;
            foreach (var perkId in runState.activePerkIds)
            {
                if (string.IsNullOrEmpty(perkId)) continue;
                if (perkCatalog != null && perkCatalog.TryGetValue(perkId, out var def) && def != null && def.consumableCorruptionDiscount > 0f)
                {
                    if (def.consumableCorruptionDiscount > maxDiscount)
                        maxDiscount = def.consumableCorruptionDiscount;
                }
                else if (string.Equals(perkId, "AliancaLegislativo", StringComparison.OrdinalIgnoreCase))
                {
                    if (0.20f > maxDiscount)
                        maxDiscount = 0.20f;
                }
            }
            return UnityEngine.Mathf.Clamp01(maxDiscount);
        }
    }
}
