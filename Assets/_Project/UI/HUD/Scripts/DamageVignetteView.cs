using System;
using System.Collections;
using System.Threading;
using CreativeAI.Gameplay;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>被弾時の赤ビネット演出。連続で被弾したら最初からやり直す。</summary>
    public class DamageVignetteView : MonoBehaviour
    {
        [Tooltip("全画面を覆う赤いビネット用の Image コンポーネント")]
        [SerializeField]
        private Image _vignetteImage;

        [Tooltip("フェードインにかかる時間（秒）")]
        [SerializeField]
        private float _fadeInDuration = 0.08f;

        [Tooltip("最大透明度を維持する時間（秒）")]
        [SerializeField]
        private float _sustainDuration = 0.05f;

        [Tooltip("フェードアウトにかかる時間（秒）")]
        [SerializeField]
        private float _fadeOutDuration = 0.6f;

        [Tooltip("ビネットの最大アルファ値(0~1)")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _maxAlpha = 0.7f;

        CancellationTokenSource _cts;
        private PlayerStatus _status;

        private void Awake()
        {
            Assert.IsNotNull(_vignetteImage, $"{name}: _vignetteImage が未設定です");
            SetAlpha(0f);
        }

        private void OnEnable()
        {
            PlayerRegistry.Changed += Bind;
            Bind(PlayerRegistry.Current);
        }

        private void OnDisable()
        {
            PlayerRegistry.Changed -= Bind;
            Bind(null);
            CancelVignette();
        }

        private void Bind(PlayerController player)
        {
            if (_status != null)
                _status.Damaged -= TriggerVignette;

            _status = player != null ? player.GetComponent<PlayerStatus>() : null;

            if (_status != null)
                _status.Damaged += TriggerVignette;
        }

        private void TriggerVignette(bool isDamageOverTime)
        {
            CancelVignette();

            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            VignetteAsync(_cts.Token).Forget();
        }

        private void CancelVignette()
        {
            if (_cts == null)
                return;
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }

        private async UniTask VignetteAsync(CancellationToken ct)
        {
            float elapsed = 0f;
            while (elapsed < _fadeInDuration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                elapsed += Time.deltaTime;
                SetAlpha(Mathf.Clamp01(elapsed / _fadeInDuration) * _maxAlpha);
            }
            SetAlpha(_maxAlpha);

            await UniTask.Delay(TimeSpan.FromSeconds(_sustainDuration), cancellationToken: ct);

            elapsed = 0f;
            while (elapsed < _fadeOutDuration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                elapsed += Time.deltaTime;
                SetAlpha(Mathf.Clamp01(1f - elapsed / _fadeOutDuration) * _maxAlpha);
            }
            SetAlpha(0f);
        }

        private void SetAlpha(float alpha)
        {
            Color c = _vignetteImage.color;
            c.a = Mathf.Clamp01(alpha);
            _vignetteImage.color = c;
        }
    }
}
