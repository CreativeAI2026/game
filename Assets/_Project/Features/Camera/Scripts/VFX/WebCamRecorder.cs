using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// Webカメラの映像を取得して、表情推定機能に渡しやすい形にする
    /// </summary>
    public class WebCamRecorder : MonoBehaviour
    {
        [SerializeField]
        private int width = 640;

        [SerializeField]
        private int height = 480;

        [SerializeField]
        private int fps = 30;

        [SerializeField]
        private RawImage display;

        private WebCamTexture texture;

        public WebCamTexture Texture => this.texture;

        void Start()
        {
            if (WebCamTexture.devices.Length == 0)
            {
                // カメラの無い環境でもゲームは続ける（顔の推論だけが動かない）
                Debug.LogWarning(
                    "[WebCamRecorder] Webカメラが見つかりません。表情の推定は行いません。"
                );
                return;
            }

            string device = WebCamTexture.devices[0].name;
            this.texture = new(device, this.width, this.height, this.fps);

            if (this.display != null)
            {
                this.display.texture = this.texture;
            }

            this.texture.Play();
        }

        void OnDestroy()
        {
            if (this.texture != null && this.texture.isPlaying)
            {
                this.texture.Stop();
            }
        }
    }
}
