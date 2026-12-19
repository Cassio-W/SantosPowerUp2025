namespace Mandato.Core
{
    /// <summary>
    /// Estado global compartilhado de pausa do jogo (ESC Pause Menu).
    /// Puro C#, zero dependências de Unity, utilizável por todas as camadas.
    /// </summary>
    public static class GamePauseState
    {
        public static bool IsPaused { get; private set; }
        public static int LastEscapeConsumedFrame { get; private set; } = -1;

        public static void SetPaused(bool paused)
        {
            IsPaused = paused;
        }

        public static void MarkEscapeConsumed(int frameCount)
        {
            LastEscapeConsumedFrame = frameCount;
        }

        public static bool WasEscapeConsumedOnFrame(int frameCount)
        {
            return LastEscapeConsumedFrame == frameCount;
        }

        public static void Reset()
        {
            IsPaused = false;
            LastEscapeConsumedFrame = -1;
        }
    }
}
