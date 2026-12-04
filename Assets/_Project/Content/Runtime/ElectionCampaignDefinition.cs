using System;
using System.Collections.Generic;
using Mandato.Core;
using UnityEngine;

namespace Mandato.Content
{
    /// <summary>
    /// Faixa de revelação das probabilidades do rival no Debate com base no Relacionamento (-100..+100).
    /// </summary>
    [Serializable]
    public class DebateRevealTier
    {
        [Range(-100, 100)]
        public int minRelation = -100;
        public DebateRevealLevel level = DebateRevealLevel.Hidden;

        public DebateRevealTier() { }

        public DebateRevealTier(int minRelation, DebateRevealLevel level)
        {
            this.minRelation = minRelation;
            this.level = level;
        }
    }

    /// <summary>
    /// Configuração de um candidato rival elegível para o Debate na TV.
    /// </summary>
    [Serializable]
    public class DebateRivalConfig
    {
        [Header("Identidade")]
        public NpcDefinition npc;
        [Tooltip("ID textual do NPC (fallback caso NpcDefinition não esteja atribuída).")]
        public string npcId = string.Empty;
        public string displayNameOverride = string.Empty;

        [Header("Alinhamento Político (usado para escolher o rival oposto ao jogador)")]
        [Tooltip("Quadrante preferencial deste candidato (ex: 'Direita Liberal', 'Esquerda Autoritária', 'Centro').")]
        public string preferredQuadrant = string.Empty;

        [Header("Perfil de IA no Debate (Pesos Base)")]
        [Range(0, 100)] public int baseAttackWeight = 34;
        [Range(0, 100)] public int baseDefendWeight = 33;
        [Range(0, 100)] public int baseManipulateWeight = 33;

        [Tooltip("Quanto a IA se adapta à ação mais repetida do jogador (0 = estática, 1 = reação máxima).")]
        [Range(0f, 1f)] public float adaptiveness = 0.35f;

        [Header("Falas por Ação no Estúdio")]
        [TextArea(1, 3)] public string attackLine = "Seu governo quebrou promessas e o povo está pagando a conta!";
        [TextArea(1, 3)] public string defendLine = "Meus números são técnicos, auditados e falam por si só.";
        [TextArea(1, 3)] public string manipulateLine = "Quem assiste em casa sabe de que lado está a verdade.";

        public string GetNpcId()
        {
            if (npc != null)
                return !string.IsNullOrEmpty(npc.id) ? npc.id : npc.name;
            return npcId ?? string.Empty;
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrEmpty(displayNameOverride))
                return displayNameOverride;
            if (npc != null && !string.IsNullOrEmpty(npc.displayName))
                return npc.displayName;
            return GetNpcId();
        }

        public string GetLineForAction(DebateAction action)
        {
            return action switch
            {
                DebateAction.Attack => attackLine,
                DebateAction.Defend => defendLine,
                DebateAction.Manipulate => manipulateLine,
                _ => string.Empty
            };
        }
    }

    /// <summary>
    /// Balanceamento completo do Macroevento de Campanha Eleitoral (Ano 4 / 2029).
    /// Classe de dados pura: usada tanto pelo <see cref="ElectionCampaignDefinition"/> (asset do editor)
    /// quanto pelos testes (via <see cref="CreateDefault"/>).
    /// </summary>
    [Serializable]
    public class ElectionBalance
    {
        [Header("Calendário Eleitoral")]
        [Tooltip("Se falso, mantém o comportamento legado (completar 48 meses = vitória automática).")]
        public bool campaignEnabled = true;
        [Tooltip("Mês em que a Campanha Eleitoral inicia (37 = Janeiro de 2029).")]
        public int startMonthIndex = 37;
        [Tooltip("Mês em que o Debate na TV substitui a proposta (42 = Junho de 2029).")]
        public int debateMonthIndex = 42;

        [Header("Conversão de Recursos (Economia → Fundos de Campanha + Corrupção)")]
        [Tooltip("Exige resolução da carta-tutorial da campanha antes de liberar a conversão.")]
        public bool requireTutorialBeforeConversion = true;
        public int economyCostPerConversion = 1;
        [Tooltip("Pontos de Fundo de Campanha gerados por conversão (padrão 3 para saldo líquido +2 contra +1 Corrupção, calibrado para meta >180).")]
        public int fundsPerConversion = 3;
        public int corruptionPerConversion = 1;
        [Tooltip("Piso mínimo de Economia após a conversão (impede auto-derrota acidental).")]
        public int minEconomyAfterConversion = 10;
        [Tooltip("Bloqueia a conversão se ela levar a Corrupção ao teto máximo.")]
        public bool blockIfCorruptionWouldMax = true;
        [Tooltip("Limite de conversões por mês (0 = sem limite).")]
        public int maxConversionsPerMonth = 0;

        [Header("Apuração Final")]
        [Tooltip("Saldo da fórmula (Popularidade + Fundos + Debate - Corrupção * peso) deve ser ESTRITAMENTE MAIOR que este valor.")]
        public int victoryThreshold = 180;
        [Tooltip("Peso da Corrupção na fórmula eleitoral (padrão 1.0).")]
        public float corruptionWeight = 1f;

        [Header("Debate na TV")]
        [Tooltip("Bônus na variável oculta Desempenho no Debate por MD3 vencida.")]
        public int bonusPerMd3Win = 20;
        [Tooltip("Quantidade de rodadas independentes de Melhor de 3 (MD3).")]
        public int md3Count = 5;
        [Tooltip("Teto de duelos por MD3 em caso de empates repetidos (ao atingir, a MD3 conta como perdida).")]
        public int maxDuelsPerMd3 = 7;
        public string debateEventId = "ElectionDebate";
        public string debateSceneName = "Event_ElectionDebate";

        [Header("Tutorial Introdutório da Campanha")]
        public CardDefinition campaignTutorialCard;
        public string campaignTutorialCardId = "card_tutorial_campanha_2029";

        [Header("Revelação de Probabilidades por Relacionamento")]
        public List<DebateRevealTier> revealTiers = new List<DebateRevealTier>();

        [Header("Candidatos Rivais")]
        public List<DebateRivalConfig> rivals = new List<DebateRivalConfig>();

        [Header("Quests que Sobrescrevem Derrota Eleitoral (Finais Secretos)")]
        public List<QuestDefinition> secretOverrideQuests = new List<QuestDefinition>();
        public List<string> secretOverrideQuestIds = new List<string>();

        public string GetTutorialCardId()
        {
            if (campaignTutorialCard != null && !string.IsNullOrEmpty(campaignTutorialCard.id))
                return campaignTutorialCard.id;
            return campaignTutorialCardId ?? string.Empty;
        }

        public List<string> GetSecretOverrideQuestIds()
        {
            var ids = new List<string>();
            if (secretOverrideQuests != null)
            {
                for (int i = 0; i < secretOverrideQuests.Count; i++)
                {
                    var q = secretOverrideQuests[i];
                    if (q == null) continue;
                    string id = !string.IsNullOrEmpty(q.id) ? q.id : q.name;
                    if (!string.IsNullOrEmpty(id) && !ids.Contains(id))
                        ids.Add(id);
                }
            }
            if (secretOverrideQuestIds != null)
            {
                for (int i = 0; i < secretOverrideQuestIds.Count; i++)
                {
                    string id = secretOverrideQuestIds[i];
                    if (!string.IsNullOrEmpty(id) && !ids.Contains(id))
                        ids.Add(id);
                }
            }
            return ids;
        }

        public DebateRivalConfig FindRival(string npcId)
        {
            if (rivals == null || rivals.Count == 0) return null;
            if (!string.IsNullOrEmpty(npcId))
            {
                for (int i = 0; i < rivals.Count; i++)
                {
                    var r = rivals[i];
                    if (r != null && string.Equals(r.GetNpcId(), npcId, StringComparison.OrdinalIgnoreCase))
                        return r;
                }
            }
            return rivals[0];
        }

        public static ElectionBalance CreateDefault()
        {
            var b = new ElectionBalance();
            b.revealTiers = new List<DebateRevealTier>
            {
                new DebateRevealTier(-100, DebateRevealLevel.Hidden),
                new DebateRevealTier(-33, DebateRevealLevel.TopActionOnly),
                new DebateRevealTier(20, DebateRevealLevel.RoundedPercentages),
                new DebateRevealTier(60, DebateRevealLevel.ExactPercentages)
            };
            b.rivals = new List<DebateRivalConfig>
            {
                new DebateRivalConfig
                {
                    npcId = "rival_direita_liberal",
                    displayNameOverride = "Senador Valério Franco",
                    preferredQuadrant = "Direita Liberal",
                    baseAttackWeight = 40,
                    baseDefendWeight = 35,
                    baseManipulateWeight = 25,
                    adaptiveness = 0.35f
                },
                new DebateRivalConfig
                {
                    npcId = "rival_esquerda_autoritaria",
                    displayNameOverride = "Comandante Helena Moura",
                    preferredQuadrant = "Esquerda Autoritária",
                    baseAttackWeight = 45,
                    baseDefendWeight = 20,
                    baseManipulateWeight = 35,
                    adaptiveness = 0.40f
                },
                new DebateRivalConfig
                {
                    npcId = "rival_direita_autoritaria",
                    displayNameOverride = "General Augusto Braga",
                    preferredQuadrant = "Direita Autoritária",
                    baseAttackWeight = 50,
                    baseDefendWeight = 30,
                    baseManipulateWeight = 20,
                    adaptiveness = 0.30f
                },
                new DebateRivalConfig
                {
                    npcId = "rival_esquerda_libertaria",
                    displayNameOverride = "Deputada Clara Tavares",
                    preferredQuadrant = "Esquerda Libertária",
                    baseAttackWeight = 25,
                    baseDefendWeight = 35,
                    baseManipulateWeight = 40,
                    adaptiveness = 0.35f
                }
            };
            return b;
        }

        /// <summary>Valida o balanceamento eleitoral. Retorna true se não houver erros.</summary>
        public bool Validate(out List<string> errors)
        {
            errors = new List<string>();

            if (startMonthIndex < 1 || startMonthIndex > RunCalendar.DefaultTotalMonths)
                errors.Add($"startMonthIndex ({startMonthIndex}) deve estar entre 1 e {RunCalendar.DefaultTotalMonths}.");

            if (debateMonthIndex < startMonthIndex || debateMonthIndex > RunCalendar.DefaultTotalMonths)
                errors.Add($"debateMonthIndex ({debateMonthIndex}) deve estar entre startMonthIndex ({startMonthIndex}) e {RunCalendar.DefaultTotalMonths}.");

            if (economyCostPerConversion <= 0)
                errors.Add("economyCostPerConversion deve ser maior que zero.");

            if (fundsPerConversion <= 0)
                errors.Add("fundsPerConversion deve ser maior que zero.");

            if (corruptionPerConversion < 0)
                errors.Add("corruptionPerConversion não pode ser negativo.");

            if (md3Count <= 0)
                errors.Add("md3Count deve ser maior que zero.");

            if (maxDuelsPerMd3 < 3)
                errors.Add("maxDuelsPerMd3 deve ser pelo menos 3 para permitir uma MD3.");

            if (bonusPerMd3Win < 0)
                errors.Add("bonusPerMd3Win não pode ser negativo.");

            if (string.IsNullOrEmpty(debateEventId))
                errors.Add("debateEventId não pode estar vazio.");

            if (rivals == null || rivals.Count == 0)
                errors.Add("É necessário configurar ao menos 1 rival em ElectionBalance.rivals.");
            else
            {
                for (int i = 0; i < rivals.Count; i++)
                {
                    var r = rivals[i];
                    if (r == null)
                    {
                        errors.Add($"Rival no índice {i} está nulo.");
                        continue;
                    }
                    if (string.IsNullOrEmpty(r.GetNpcId()))
                        errors.Add($"Rival no índice {i} não possui NpcDefinition nem npcId.");
                    if (r.baseAttackWeight + r.baseDefendWeight + r.baseManipulateWeight <= 0)
                        errors.Add($"Rival '{r.GetDisplayName()}' possui soma de pesos base igual a zero.");
                }
            }

            if (revealTiers == null || revealTiers.Count == 0)
                errors.Add("É necessário configurar ao menos 1 faixa em revealTiers.");

            return errors.Count == 0;
        }
    }

    /// <summary>
    /// Configuração estática da Campanha Eleitoral de 2029 (conteúdo imutável em runtime).
    /// Opcional: sem este asset, o jogo usa <see cref="ElectionBalance.CreateDefault"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ElectionCampaignDefinition", menuName = "Mandato/Election Campaign Definition")]
    public class ElectionCampaignDefinition : ScriptableObject
    {
        public ElectionBalance balance = ElectionBalance.CreateDefault();

        public static CardDefinition CreateDefaultTutorialCard(string id = "card_tutorial_campanha_2029")
        {
            var card = CardDefinition.CreateRuntimeInstance(
                id: string.IsNullOrEmpty(id) ? "card_tutorial_campanha_2029" : id,
                title: "Ano Eleitoral 2029 — Campanha Aberta",
                description: "O último ano de mandato começou! A partir de agora, acesse a aba CAMPANHA 2029 no computador presidencial para converter Economia em Fundos de Campanha (atenção: cada desvio eleva a Corrupção). Em Junho haverá o Debate na TV. No fim de Dezembro, sua Taxa de Elegibilidade precisará superar 180 pontos para garantir a reeleição.",
                left: new ChoiceDefinition("Entendido, iniciar campanha!", new StatBlock(0, 0, 0, 0, 0)),
                right: new ChoiceDefinition("Rumo à reeleição!", new StatBlock(0, 0, 0, 0, 0)),
                isTutorial: true
            );
            card.categoryTag = "CampaignTutorial";
            card.npcId = "Chefe de Campanha";
            return card;
        }
    }
}
