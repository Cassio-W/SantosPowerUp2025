using System;
using UnityEngine;

namespace Mandato.Core
{
    public enum PoliticalIdeology
    {
        None,
        Ditadura,
        Libertarianismo,
        Socialismo,
        Tradicionalismo,
        Ambientalismo
    }

    [Serializable]
    public class PoliticalAxis
    {
        public const int MinValue = -10;
        public const int MaxValue = 10;
        public const int Center = 0;

        public const int DefaultProposalStep = 2;
        public const int DefaultRelationStep = 1;

        [Range(MinValue, MaxValue)]
        public int x = Center; // -10 (Esquerda) a +10 (Direita)

        [Range(MinValue, MaxValue)]
        public int y = Center; // -10 (Liberal) a +10 (Autoritário)

        public bool isLocked = false;

        public PoliticalAxis()
        {
            x = Center;
            y = Center;
            isLocked = false;
        }

        public PoliticalAxis(int initialX, int initialY, bool locked = false)
        {
            x = Clamp(initialX);
            y = Clamp(initialY);
            isLocked = locked;
        }

        public void Lock() => isLocked = true;
        public void Unlock() => isLocked = false;

        public void ApplyDelta(int deltaX, int deltaY)
        {
            if (isLocked) return;

            x = Clamp(x + deltaX);
            y = Clamp(y + deltaY);
        }

        /// <summary>
        /// Desloca as coordenadas do eixo na direção de um ponto alvo (targetX, targetY)
        /// por um valor fixo de passo em cada coordenada.
        /// Não ultrapassa o valor alvo e respeita os limites [-10, 10] e isLocked.
        /// Retorna o delta efetivamente aplicado (deltaX, deltaY).
        /// </summary>
        public (int deltaX, int deltaY) MoveTowards(int targetX, int targetY, int step)
        {
            if (isLocked || step <= 0) return (0, 0);

            targetX = Clamp(targetX);
            targetY = Clamp(targetY);

            int deltaX = 0;
            if (x < targetX)
            {
                deltaX = Math.Min(step, targetX - x);
            }
            else if (x > targetX)
            {
                deltaX = -Math.Min(step, x - targetX);
            }

            int deltaY = 0;
            if (y < targetY)
            {
                deltaY = Math.Min(step, targetY - y);
            }
            else if (y > targetY)
            {
                deltaY = -Math.Min(step, y - targetY);
            }

            x = Clamp(x + deltaX);
            y = Clamp(y + deltaY);

            return (deltaX, deltaY);
        }

        public bool IsInRange(int minX, int maxX, int minY, int maxY)
        {
            return x >= minX && x <= maxX && y >= minY && y <= maxY;
        }

        public PoliticalIdeology ActiveIdeology
        {
            get
            {
                if (IsInRange(MinValue, 2, 3, MaxValue))
                    return PoliticalIdeology.Ditadura;

                if (IsInRange(3, MaxValue, -2, MaxValue))
                    return PoliticalIdeology.Tradicionalismo;

                if (IsInRange(-2, MaxValue, MinValue, -3))
                    return PoliticalIdeology.Libertarianismo;

                if (IsInRange(MinValue, -3, MinValue, 2))
                    return PoliticalIdeology.Socialismo;

                if (IsInRange(-2, 0, -2, 0) && !(x == 0 && y == 0))
                    return PoliticalIdeology.Ambientalismo;

                return PoliticalIdeology.None;
            }
        }

        public PoliticalIdeology ActiveEffectiveIdeology => isLocked ? ActiveIdeology : PoliticalIdeology.None;

        public bool HasActiveIdeologyEffect => ActiveEffectiveIdeology != PoliticalIdeology.None;

        public string ActiveIdeologyShortCode => ActiveEffectiveIdeology switch
        {
            PoliticalIdeology.Ditadura => "DIT",
            PoliticalIdeology.Libertarianismo => "LIB",
            PoliticalIdeology.Socialismo => "SOC",
            PoliticalIdeology.Tradicionalismo => "TRD",
            PoliticalIdeology.Ambientalismo => "AMB",
            _ => string.Empty
        };

        public string ActiveIdeologyName => ActiveIdeology switch
        {
            PoliticalIdeology.Ditadura => "Ditadura",
            PoliticalIdeology.Libertarianismo => "Libertarianismo",
            PoliticalIdeology.Socialismo => "Socialismo",
            PoliticalIdeology.Tradicionalismo => "Tradicionalismo",
            PoliticalIdeology.Ambientalismo => "Ambientalismo",
            _ => "Centro"
        };

        public string ActiveIdeologyPerkName => ActiveIdeology switch
        {
            PoliticalIdeology.Ditadura => "Imunidade Populacional",
            PoliticalIdeology.Libertarianismo => "Livre Mercado",
            PoliticalIdeology.Socialismo => "Populismo Total",
            PoliticalIdeology.Tradicionalismo => "Teocracia",
            PoliticalIdeology.Ambientalismo => "Mãe Natureza",
            _ => string.Empty
        };

        public string ActiveIdeologyPerkDescription => ActiveIdeology switch
        {
            PoliticalIdeology.Ditadura => "A Popularidade pode chegar a 0% sem Game Over contanto que a Soberania esteja em pelo menos 50%.",
            PoliticalIdeology.Libertarianismo => "Soberania e Economia ficam conectadas: sempre que uma for alterada, a outra também é.",
            PoliticalIdeology.Socialismo => "A Popularidade aumenta em 5% sempre que houver perda de Economia ou Soberania.",
            PoliticalIdeology.Tradicionalismo => "Nenhum atributo pode ganhar ou perder mais de 20% por mês.",
            PoliticalIdeology.Ambientalismo => "Ganhos de Meio-Ambiente concedem 25% desse ganho a outro atributo aleatório; ganhos de Soberania são reduzidos em 25%.",
            _ => string.Empty
        };

        public string Quadrant
        {
            get
            {
                if (Mathf.Abs(x) <= 2 && Mathf.Abs(y) <= 2)
                    return "Centro";

                if (x < -2)
                {
                    if (y > 2) return "Esquerda Autoritária";
                    if (y < -2) return "Esquerda Libertária";
                    return "Centro-Esquerda";
                }

                if (x > 2)
                {
                    if (y > 2) return "Direita Autoritária";
                    if (y < -2) return "Direita Liberal";
                    return "Centro-Direita";
                }

                return y > 2 ? "Governança Autoritária" : "Governança Liberal";
            }
        }

        public PoliticalAxis Clone()
        {
            return new PoliticalAxis(x, y, isLocked);
        }

        public static int Clamp(int value)
        {
            if (value < MinValue) return MinValue;
            if (value > MaxValue) return MaxValue;
            return value;
        }
    }
}
