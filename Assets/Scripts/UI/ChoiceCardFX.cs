using System;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Glow flash for the picture answer cards: the card lights up green when the
    // answer is right, red when it is wrong, then fades back after a moment.
    public class ChoiceCardFX : MonoBehaviour
    {
        public Image glow;          // colored overlay covering the whole card
        public Image cardBg;        // card background, tinted while the flash plays
        public Image[] ring;        // 4 border strips that light up with the flash
        public float flashIn = 0.10f;
        public float hold = 0.45f;
        public float fadeOut = 0.30f;
        public float peakAlpha = 0.55f;

        float _t;
        bool _playing;
        Color _color;
        Color _baseBg = Color.white;
        bool _haveBase;
        Action _onDone;

        public bool Playing { get { return _playing; } }

        public void Play(Color color, Action onDone)
        {
            _color = color;
            _onDone = onDone;
            _t = 0f;
            _playing = true;
            if (cardBg != null && !_haveBase) { _baseBg = cardBg.color; _haveBase = true; }
            if (glow != null)
            {
                var c = color; c.a = 0f;
                glow.color = c;
                glow.gameObject.SetActive(true);
            }
            if (ring != null)
                foreach (var r in ring) if (r != null) { r.color = color; r.gameObject.SetActive(true); }
        }

        void Update()
        {
            if (!_playing) return;
            _t += Time.unscaledDeltaTime;
            float total = flashIn + hold + fadeOut;
            float a;
            if (_t < flashIn) a = Mathf.Lerp(0f, peakAlpha, _t / Mathf.Max(0.01f, flashIn));
            else if (_t < flashIn + hold)
                a = peakAlpha * (0.88f + 0.12f * Mathf.Sin((_t - flashIn) * 24f)); // soft shimmer while lit
            else a = Mathf.Lerp(peakAlpha, 0f, (_t - flashIn - hold) / Mathf.Max(0.01f, fadeOut));

            if (glow != null) { var c = _color; c.a = Mathf.Clamp01(a); glow.color = c; }
            if (cardBg != null) cardBg.color = Color.Lerp(_baseBg, _color, Mathf.Clamp01(a) * 1.4f);

            float k = Mathf.Clamp01(_t / total);
            transform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(k * Mathf.PI));

            if (_t >= total)
            {
                _playing = false;
                transform.localScale = Vector3.one;
                if (glow != null) glow.gameObject.SetActive(false);
                if (cardBg != null) cardBg.color = _baseBg;
                if (ring != null) foreach (var r in ring) if (r != null) r.gameObject.SetActive(false);
                var cb = _onDone;
                _onDone = null;
                if (cb != null) cb();
            }
        }
    }
}
