using UnityEngine;
using UnityEngine.InputSystem;

namespace AshenOath.Core
{
    /// <summary>
    /// Cheat: pressing 9 nine times in a row grants 10,000 coins, saved immediately. Any other key
    /// or a pause longer than MaxGap starts the count again.
    /// </summary>
    public sealed class CoinCheat : MonoBehaviour
    {
        const int Presses = 9;
        const int Reward = 10000;
        const float MaxGap = 1.5f;

        int _count;
        float _lastPress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("[CoinCheat]");
            DontDestroyOnLoad(go);
            go.AddComponent<CoinCheat>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame) return;

            bool nine = keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame;
            if (!nine || Time.unscaledTime - _lastPress > MaxGap) _count = 0;
            if (!nine) return;

            _lastPress = Time.unscaledTime;
            if (++_count < Presses) return;
            _count = 0;

            var root = GameRoot.Instance;
            if (root == null) return;
            root.Save.Data.coins += Reward;
            root.Save.Write();
            root.Audio.Play(root.Config.audio.purchase);
        }
    }
}
