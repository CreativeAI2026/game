using System;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    public class Manager : MonoBehaviour
    {
        [SerializeField]
        private Mode mode = Mode.Exaggerate;

        [Tooltip("プレイヤーの視界に対応するカメラで初期化すること")]
        [SerializeField]
        private Camera view;

        [Header("Module")]
        [SerializeField]
        SceneRecorder sceneRecorder;

        [SerializeField]
        WebCamRecorder webCamRecorder;

        [SerializeField]
        Inferer inferer;

        [SerializeField]
        PostProcessor postProcessor;

        [SerializeField]
        Exporter exporter;

        private MonoBehaviour[] modules;

        private void ForEachModule(Action<MonoBehaviour> action)
        {
            Array.ForEach(this.modules, action);
        }

        void Awake()
        {
            this.modules = new MonoBehaviour[]
            {
                this.sceneRecorder,
                this.webCamRecorder,
                this.inferer,
                this.postProcessor,
                this.exporter,
            };

            ForEachModule(arg => arg.enabled = false);

            switch (this.mode)
            {
                case Mode.Train:

                    this.sceneRecorder.enabled = true;
                    this.webCamRecorder.enabled = true;
                    // this.postProcessor.enabled = true; // optional
                    this.exporter.enabled = true;

                    break;
                case Mode.Exaggerate:

                    this.sceneRecorder.enabled = true;
                    this.inferer.enabled = true;
                    this.postProcessor.enabled = true;

                    break;
                default:

                    ForEachModule(arg => arg.enabled = true);

                    break;
            }
        }

        public enum Mode
        {
            None,
            Train,
            Exaggerate,
        }
    }
}
