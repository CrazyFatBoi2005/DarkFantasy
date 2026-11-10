using System;
using UnityEngine;

namespace DarkFantasy.Voice
{
    /// Прослойка над голосовым middleware (сейчас Vivox, см. design/25-voice-chat.md).
    /// Игровой код говорит только с этим интерфейсом — переезд на Dissonance не трогает игру.
    public interface IVoiceService
    {
        bool IsConnected { get; }

        /// Голос удалённого игрока появился в сцене как обычный AudioSource
        /// (цепочка голосовых эффектов уже навешана). Ключ — id участника.
        event Action<string, AudioSource> PlayerVoiceReady;

        /// Участник ушёл, его AudioSource уничтожен.
        event Action<string> PlayerVoiceLost;

        void SetSelfMuted(bool muted);
    }
}
