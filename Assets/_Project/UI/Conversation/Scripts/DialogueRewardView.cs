using System.Collections;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>会話中の入手表示。アイテム画像か3D武器モデルを出し、登場・退場の演出を行う。</summary>
    public sealed class DialogueRewardView : MonoBehaviour
    {
        // 武器モデルだけを撮るためのレイヤー(キャラタブのプレビューと同じ)
        private const int RewardLayer = 31;

        [Header("アイテム")]
        [SerializeField]
        private Image _itemImage;

        [SerializeField]
        private Image _itemBackdrop;

        [SerializeField]
        private Sprite _defaultItemSprite; // アイテムの画像が引けなかったときの画像

        [SerializeField]
        private Vector2 _itemSize = new(256f, 256f);

        [SerializeField]
        private Vector2 _position = new(0f, 220f); // Canvas 中央からのオフセット(ウィンドウの上あたり)

        [Header("武器")]
        [SerializeField]
        private RawImage _weaponImage;

        [SerializeField]
        private Image _weaponBackdrop;

        [SerializeField]
        private Vector3 _weaponModelEuler = new(10f, -20f, 0f); // 静止表示するモデルの傾き(見栄えの3/4アングル)

        [SerializeField, Min(64)]
        private int _weaponTextureSize = 512; // RenderTexture の解像度

        [SerializeField, Min(1f)]
        private Vector2 _weaponImageSize = new(640f, 360f); // 武器表示枠(横長。刀に合わせた比率)

        [SerializeField, Min(0.1f)]
        private float _weaponFrameFill = 1.3f; // 投影サイズへの余白率(1.0でぴったり。小さいほど大きく写る)

        [SerializeField]
        private Color _weaponBackdropColor = new(0.88f, 0.9f, 0.93f, 0.95f); // 武器背後の枠のふちの色

        private bool _itemPinned; // 話題のアイテムとして出している間(台詞を送っても消さない)
        private GameObject _weaponRig;
        private RenderTexture _renderTexture;

        private void OnDisable() => HideAll();

        /// <summary>アイテム画像を登場前の状態で出す。<paramref name="icon"/> が null なら既定の画像を使う。</summary>
        public void ShowItem(Sprite icon)
        {
            HideItem();
            if (icon == null)
                icon = _defaultItemSprite;
            if (icon == null)
            {
                Debug.LogWarning("[DialogueRewardView] 受け取りアイテムの Sprite が未設定です。");
                return;
            }
            if (_itemImage == null || _itemBackdrop == null)
            {
                Debug.LogWarning("[DialogueRewardView] Prefab のアイテム表示枠が未設定です。");
                return;
            }
            _itemImage.sprite = icon;
            _itemMask ??= RevealMask.Create("ItemRevealMask", _itemBackdrop, _itemImage);
            Vector2 backdropSize = _itemSize + new Vector2(150f, 110f);
            SetSize(_itemImage.rectTransform, _itemSize);
            SetSize(_itemBackdrop.rectTransform, backdropSize);
            _itemBackdrop.gameObject.SetActive(true);
            _itemImage.gameObject.SetActive(true);
            _itemMask.Place(_position, backdropSize);
            _itemMask.SetOpen(0f);
        }

        /// <summary>
        /// 話に出てくるアイテムを、<see cref="HideItem"/> か会話の終わりまで出したままにする絵として出す(登場前の状態)。
        /// 台詞を送っても消えない(<see cref="HideUnpinned"/> で残る)。
        /// </summary>
        public void ShowPinnedItem(Sprite icon)
        {
            ShowItem(icon);
            _itemPinned = true;
        }

        /// <summary>武器モデルを撮って登場前の状態で出す。出せなければ false。</summary>
        public bool ShowWeapon(GameObject prefab)
        {
            HideWeapon();
            if (prefab == null)
            {
                Debug.LogWarning("[DialogueRewardView] 武器モデルが未設定です。");
                return false;
            }
            if (_weaponImage == null || _weaponBackdrop == null)
            {
                Debug.LogWarning("[DialogueRewardView] Prefab の武器表示枠が未設定です。");
                return false;
            }

            _weaponRig = new GameObject("WeaponGetRig");
            _weaponRig.transform.position = new Vector3(0f, -10000f, 0f);
            var model = Instantiate(prefab, _weaponRig.transform);
            model.transform.SetLocalPositionAndRotation(
                Vector3.zero,
                Quaternion.Euler(_weaponModelEuler)
            );
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = RewardLayer;
            if (!TryComputeBounds(model, out var bounds))
            {
                Debug.LogWarning(
                    "[DialogueRewardView] 武器モデルに Renderer がなく表示できません。"
                );
                HideWeapon();
                return false;
            }

            float aspect = _weaponImageSize.x / _weaponImageSize.y;
            float radius = Mathf.Max(0.01f, bounds.extents.magnitude);
            float distance = radius * 2f + 1f;
            var cameraObject = new GameObject("WeaponGetCamera");
            cameraObject.transform.SetParent(_weaponRig.transform, true);
            cameraObject.transform.SetPositionAndRotation(
                bounds.center + Vector3.back * distance,
                Quaternion.identity
            );
            var camera = cameraObject.AddComponent<Camera>();
            // モデルは動かないので、毎フレームは描かず最後に1回だけ RenderTexture に撮る
            camera.enabled = false;
            camera.cullingMask = 1 << RewardLayer;
            camera.orthographic = true;
            float neededSize = Mathf.Max(bounds.extents.y, bounds.extents.x / aspect);
            camera.orthographicSize = Mathf.Max(0.01f, neededSize) * _weaponFrameFill;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + radius * 2f + 1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.antialiasing = AntialiasingMode.None;
            cameraData.renderShadows = false;

            AddLight(
                bounds.center + new Vector3(radius, radius * 1.5f, -distance),
                radius * 20f,
                4f
            );
            AddLight(
                bounds.center + new Vector3(-radius, radius * 0.5f, -distance * 0.5f),
                radius * 20f,
                1.5f
            );

            int width = Mathf.RoundToInt(_weaponTextureSize * aspect);
            _renderTexture = new RenderTexture(
                width,
                _weaponTextureSize,
                16,
                RenderTextureFormat.ARGB32
            );
            _renderTexture.Create();
            camera.targetTexture = _renderTexture;
            RenderOnce(camera, _renderTexture);

            _weaponBackdrop.color = _weaponBackdropColor;
            _weaponMask ??= RevealMask.Create("WeaponRevealMask", _weaponBackdrop, _weaponImage);
            SetSize(_weaponBackdrop.rectTransform, _weaponImageSize);
            _weaponImage.texture = _renderTexture;
            SetSize(_weaponImage.rectTransform, _weaponImageSize);
            _weaponBackdrop.gameObject.SetActive(true);
            _weaponImage.gameObject.SetActive(true);
            _weaponMask.Place(_position, _weaponImageSize);
            _weaponMask.SetOpen(0f);
            return true;
        }

        /// <summary>アイテム画像の登場演出。入手のときは効果音を鳴らし、話に出てくるだけのとき(item.show)は鳴らさない。</summary>
        public IEnumerator AnimateItemIn(bool playSound = true)
        {
            if (playSound)
                GameSounds.Play(s => s.ItemGet, this);
            return AnimateIn(_itemMask);
        }

        /// <summary>アイテム画像の退場演出。</summary>
        public IEnumerator AnimateItemOut() => AnimateOut(_itemMask);

        /// <summary>武器の登場演出。</summary>
        public IEnumerator AnimateWeaponIn()
        {
            GameSounds.Play(s => s.WeaponGet, this);
            return AnimateIn(_weaponMask);
        }

        /// <summary>武器の退場演出。</summary>
        public IEnumerator AnimateWeaponOut() => AnimateOut(_weaponMask);

        /// <summary>台詞を送るたびの片付け。入手表示は消すが、出したままにしている話題のアイテム(<see cref="ShowPinnedItem"/>)は残す。</summary>
        public void HideUnpinned()
        {
            HideWeapon();
            if (!_itemPinned)
                HideItem();
        }

        /// <summary>出ている入手表示をすべて片付ける。</summary>
        public void HideAll()
        {
            HideItem();
            HideWeapon();
        }

        /// <summary>アイテム画像を片付ける。</summary>
        public void HideItem()
        {
            _itemPinned = false;
            SetActive(_itemImage, false);
            SetActive(_itemBackdrop, false);
        }

        /// <summary>武器の表示を片付け、撮影用のリグと RenderTexture を破棄する。</summary>
        public void HideWeapon()
        {
            SetActive(_weaponImage, false);
            SetActive(_weaponBackdrop, false);
            if (_weaponRig != null)
                Destroy(_weaponRig);
            _weaponRig = null;
            if (_renderTexture == null)
                return;
            _renderTexture.Release();
            Destroy(_renderTexture);
            _renderTexture = null;
        }

        // 枠の中身を中央から切り抜くマスク。最初に表示するときに作って使い回す
        private RevealMask _itemMask;
        private RevealMask _weaponMask;

        private static void SetActive(Graphic graphic, bool active)
        {
            if (graphic != null)
                graphic.gameObject.SetActive(active);
        }

        // マスクの子として中央に置き、大きさだけ決める(位置はマスク側が持つ)
        private static void SetSize(RectTransform rect, Vector2 size)
        {
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private static IEnumerator AnimateIn(RevealMask mask)
        {
            if (mask == null) // 表示に失敗して出ていないときは演出もしない
                yield break;
            const float duration = 0.32f;
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                mask.SetOpen(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            mask.SetOpen(1f);
        }

        private static IEnumerator AnimateOut(RevealMask mask)
        {
            if (mask == null)
                yield break;
            const float duration = 0.2f;
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                mask.SetOpen(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            mask.SetOpen(0f);
        }

        /// <summary>枠の中身を、中央の横線から上下に開いて見せるマスク。</summary>
        private sealed class RevealMask
        {
            private const float LineHeight = 3f; // 開き始めの横線の太さ

            private readonly RectTransform _rect;
            private Vector2 _fullSize;

            private RevealMask(RectTransform rect) => _rect = rect;

            /// <summary>背景と中身を子にしたマスクを作る。元の親と並び順は引き継ぐ。</summary>
            public static RevealMask Create(string name, Graphic backdrop, Graphic content)
            {
                var original = backdrop.transform;
                var go = new GameObject(name, typeof(RectTransform), typeof(RectMask2D));
                var rect = (RectTransform)go.transform;
                rect.SetParent(original.parent, false);
                rect.SetSiblingIndex(original.GetSiblingIndex());
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                backdrop.transform.SetParent(rect, false);
                content.transform.SetParent(rect, false);
                return new RevealMask(rect);
            }

            /// <summary>マスクの中心位置と、全部開いたときの大きさを決める。</summary>
            public void Place(Vector2 position, Vector2 fullSize)
            {
                _fullSize = fullSize;
                _rect.anchoredPosition = position;
            }

            /// <summary>開き具合を決める(0 = 横線、1 = 全部見える)。</summary>
            public void SetOpen(float open) =>
                _rect.sizeDelta = new Vector2(
                    _fullSize.x,
                    Mathf.Lerp(LineHeight, _fullSize.y, Mathf.Clamp01(open))
                );
        }

        private static void RenderOnce(Camera camera, RenderTexture destination)
        {
            if (GraphicsSettings.currentRenderPipeline != null)
                RenderPipeline.SubmitRenderRequest(
                    camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = destination }
                );
            else
                camera.Render();
        }

        private static float FrameDelta() => Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);

        private void AddLight(Vector3 position, float range, float intensity)
        {
            var lightObject = new GameObject("WeaponGetLight");
            lightObject.transform.SetParent(_weaponRig.transform, true);
            lightObject.transform.position = position;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.cullingMask = 1 << RewardLayer;
            light.range = range;
            light.intensity = intensity;
        }

        private static bool TryComputeBounds(GameObject target, out Bounds bounds)
        {
            var renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return true;
        }
    }
}
