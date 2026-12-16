using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲの体の、実体を失っている間の見た目。体を薄くし、矢が通り抜けた所に、ふちが霧のように崩れた穴を開けて閉じる。
    /// 穴の形は TBoss の幻影と同じ（IllusionBodyHole.hlsl）。いつ薄くするか・どこに穴を開けるかは KurageBossBodyPhasing が決める。
    ///
    /// 体のマテリアルは2種類ある。
    ///   - KurageNoiseGradient（体・顔）: 元から半透明で、穴と薄さの処理を持っている。マテリアルはそのまま、値だけ渡す
    ///   - URP Lit（触手・目・まつげ・わっか）: 穴を開けられない。間だけ、同じ見た目の半透明の穴あき版（IllusionBodyHole）に差し替え、
    ///     色の a で薄くする（不透明のままでは薄くできないため）
    /// どちらにも当てはまらないマテリアル（ポータルなど）は変えない。
    /// </summary>
    public sealed class KurageBossBodyPhasingLook : MonoBehaviour
    {
        [Serializable]
        private struct LitPair
        {
            [Tooltip("普段のマテリアル（URP Lit）")]
            public Material Original;

            [Tooltip("差し替える、同じ見た目の半透明の穴あき版（IllusionBodyHole）")]
            public Material Phasing;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BodyFadeId = Shader.PropertyToID("_KurageBodyFade");
        private static readonly int HoleId = Shader.PropertyToID("_IllusionHole");
        private static readonly int HoleNoiseScaleId = Shader.PropertyToID("_HoleNoiseScale");
        private static readonly int HoleNoiseAmountId = Shader.PropertyToID("_HoleNoiseAmount");
        private static readonly int HoleRiseSpeedId = Shader.PropertyToID("_HoleRiseSpeed");
        private static readonly int HoleEdgeWidthId = Shader.PropertyToID("_HoleEdgeWidth");
        private static readonly int HoleEdgeColorId = Shader.PropertyToID("_HoleEdgeColor");

        [Tooltip("体のモデルのルート。この下の描画を変える")]
        [SerializeField]
        private Transform _modelRoot;

        [Tooltip(
            "穴と薄さの処理を持つ体のマテリアル（KurageNoiseGradient）。差し替えずに値だけ渡す"
        )]
        [SerializeField]
        private Material[] _inPlaceMaterials;

        [Tooltip("URP Lit の部分の、普段のマテリアルと差し替える半透明の穴あき版の組")]
        [SerializeField]
        private LitPair[] _litPairs;

        [Header("薄さ")]
        [Tooltip(
            "実体を失っている間の薄さ（0: 普段、1: 見えない）。向こうの的が透けて見え、体の形も分かる程度にする"
        )]
        [SerializeField, Range(0f, 1f)]
        private float _phasedFade = 0.55f;

        [Tooltip("薄くなる・戻るのにかける時間（秒）")]
        [SerializeField, Min(0.01f)]
        private float _fadeSeconds = 0.6f;

        [Header("穴")]
        [Tooltip(
            "穴の、画面から見た半径（m）の時間変化（横軸: 経過の割合 0〜1）。一気に開いて、ゆっくり閉じる形にする。体が大きいので幻影より大きくする"
        )]
        [SerializeField]
        private AnimationCurve _holeRadius = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 30f),
            new Keyframe(0.12f, 1.6f),
            new Keyframe(0.35f, 1.3f),
            new Keyframe(1f, 0f, -1.5f, 0f)
        );

        [Tooltip("穴が開いてから閉じきるまで（秒）")]
        [SerializeField, Min(0.05f)]
        private float _holeSeconds = 0.7f;

        [Tooltip("ふちの崩れの細かさ（1m あたりの模様の数）")]
        [SerializeField, Min(0f)]
        private float _holeNoiseScale = 1.5f;

        [Tooltip("ふちの崩れの深さ（m）")]
        [SerializeField, Min(0f)]
        private float _holeNoiseAmount = 0.5f;

        [Tooltip("崩れの模様が立ちのぼる速さ（m/秒）")]
        [SerializeField]
        private float _holeRiseSpeed = 0.8f;

        [Tooltip("ふちを光の色に染める幅（m）")]
        [SerializeField, Min(0.01f)]
        private float _holeEdgeWidth = 0.4f;

        [Tooltip("ふちの光の色（a: 染める強さ）。的や溜めの光と同じ系統にする")]
        [SerializeField]
        private Color _holeEdgeColor = new Color(1f, 0.84f, 0.55f, 0.9f);

        private sealed class RendererSlots
        {
            public Renderer Renderer;
            public Material[] Originals;
            public Material[] Phasing;

            // 値を渡すスロットか（ポータルなど変えないスロットは false）
            public bool[] Controlled;

            // Lit の差し替えのスロットなら普段の色（薄さを a に掛ける元）、体のマテリアルなら null
            public Color?[] LitBaseColors;
        }

        private readonly List<RendererSlots> _slots = new();
        private MaterialPropertyBlock _block;

        private float _fade;
        private float _fadeTarget;
        private bool _swapped;

        private bool _isHoleOpen;
        private Vector3 _holeLocalCenter;
        private float _holeElapsed;

        private void Awake()
        {
            Assert.IsNotNull(_modelRoot, $"{name}: 体のモデルのルートが設定されていません");
            _block = new MaterialPropertyBlock();
            CollectRenderers();
        }

        /// <summary>体を薄くし始める（実体を失う）。</summary>
        public void Phase() => _fadeTarget = _phasedFade;

        /// <summary>体を普段の濃さへ戻し始める。戻りきったら普段のマテリアルへ戻す。</summary>
        public void Restore() => _fadeTarget = 0f;

        /// <summary>体の worldPoint の所に穴を開けて閉じる。続けて呼ばれたら、新しい位置で開け直す。</summary>
        public void OpenHole(Vector3 worldPoint)
        {
            // 体は揺れ続けるので、中心はモデルの基準からの位置で覚え、描くたびに今の位置へ直す
            _holeLocalCenter = _modelRoot.InverseTransformPoint(worldPoint);
            _holeElapsed = 0f;
            _isHoleOpen = true;
        }

        private void LateUpdate()
        {
            _fade = Mathf.MoveTowards(
                _fade,
                _fadeTarget,
                _phasedFade * Time.deltaTime / _fadeSeconds
            );
            if (_isHoleOpen)
            {
                _holeElapsed += Time.deltaTime;
                if (_holeElapsed >= _holeSeconds)
                    _isHoleOpen = false;
            }

            bool needsPhasing = _fade > 0f || _fadeTarget > 0f || _isHoleOpen;
            if (needsPhasing != _swapped)
                Swap(needsPhasing);
            if (_swapped)
                Apply();
        }

        private void CollectRenderers()
        {
            var phasingByOriginal = new Dictionary<Material, Material>();
            foreach (LitPair pair in _litPairs)
            {
                Assert.IsNotNull(
                    pair.Original,
                    $"{name}: 差し替えの組に普段のマテリアルがありません"
                );
                Assert.IsNotNull(
                    pair.Phasing,
                    $"{name}: {pair.Original.name} の穴あき版がありません"
                );
                phasingByOriginal[pair.Original] = pair.Phasing;
            }
            var inPlace = new HashSet<Material>(_inPlaceMaterials);

            foreach (Renderer renderer in _modelRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer or TrailRenderer or LineRenderer)
                    continue;

                Material[] originals = renderer.sharedMaterials;
                var phasing = new Material[originals.Length];
                var litColors = new Color?[originals.Length];
                var controlled = new bool[originals.Length];
                bool changes = false;
                for (int i = 0; i < originals.Length; i++)
                {
                    Material original = originals[i];
                    phasing[i] = original;
                    if (original == null)
                        continue;
                    if (phasingByOriginal.TryGetValue(original, out Material litPhasing))
                    {
                        phasing[i] = litPhasing;
                        litColors[i] = original.GetColor(BaseColorId);
                        controlled[i] = true;
                    }
                    else if (inPlace.Contains(original))
                        controlled[i] = true;
                    changes |= controlled[i];
                }
                if (!changes)
                    continue;

                _slots.Add(
                    new RendererSlots
                    {
                        Renderer = renderer,
                        Originals = originals,
                        Phasing = phasing,
                        Controlled = controlled,
                        LitBaseColors = litColors,
                    }
                );
            }
            Assert.IsTrue(_slots.Count > 0, $"{name}: 薄くする体の描画が見つかりません");
        }

        private void Swap(bool phasing)
        {
            _swapped = phasing;
            foreach (RendererSlots slots in _slots)
            {
                slots.Renderer.sharedMaterials = phasing ? slots.Phasing : slots.Originals;
                if (!phasing)
                {
                    // 渡していた値を空にして、普段の見た目（マテリアルの値）に戻す
                    _block.Clear();
                    for (int i = 0; i < slots.Originals.Length; i++)
                    {
                        if (slots.Controlled[i])
                            slots.Renderer.SetPropertyBlock(_block, i);
                    }
                }
            }
        }

        private void Apply()
        {
            Vector4 hole = Vector4.zero;
            if (_isHoleOpen)
            {
                Vector3 center = _modelRoot.TransformPoint(_holeLocalCenter);
                float radius = Mathf.Max(0f, _holeRadius.Evaluate(_holeElapsed / _holeSeconds));
                hole = new Vector4(center.x, center.y, center.z, radius);
            }

            foreach (RendererSlots slots in _slots)
            {
                for (int i = 0; i < slots.Phasing.Length; i++)
                {
                    if (!slots.Controlled[i])
                        continue;
                    _block.Clear();
                    _block.SetVector(HoleId, hole);
                    _block.SetFloat(HoleNoiseScaleId, _holeNoiseScale);
                    _block.SetFloat(HoleNoiseAmountId, _holeNoiseAmount);
                    _block.SetFloat(HoleRiseSpeedId, _holeRiseSpeed);
                    _block.SetFloat(HoleEdgeWidthId, _holeEdgeWidth);
                    _block.SetColor(HoleEdgeColorId, _holeEdgeColor);
                    if (slots.LitBaseColors[i] is Color baseColor)
                    {
                        baseColor.a *= 1f - _fade;
                        _block.SetColor(BaseColorId, baseColor);
                    }
                    else
                        _block.SetFloat(BodyFadeId, _fade);
                    slots.Renderer.SetPropertyBlock(_block, i);
                }
            }
        }

        private void OnDisable()
        {
            _fade = 0f;
            _fadeTarget = 0f;
            _isHoleOpen = false;
            if (_swapped)
                Swap(false);
        }
    }
}
