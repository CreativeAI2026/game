using Unity.Cinemachine;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// TutorialBossCapturedState の各フェーズに合わせて Cinemachine Virtual Camera の Priority を切り替える。
    /// GrabEscapeEvents（イベントバス）を購読して切り替えるので、ボス側はカメラを直接知らなくてよい。
    /// </summary>
    public class GrabCameraController : MonoBehaviour
    {
        [Header("Cinemachine Cameras")]
        [Tooltip("引き寄せフェーズ用カメラ")]
        public CinemachineCamera vcamPull;

        [Tooltip("電撃ダメージフェーズ用カメラ（顔横アングル等）")]
        public CinemachineCamera vcamDamage;

        [Tooltip("脱出成功フェーズ用カメラ")]
        public CinemachineCamera vcamEscape;

        private void OnEnable()
        {
            GrabEscapeEvents.OnCameraPull += StartPullPhase;
            GrabEscapeEvents.OnCameraDamage += StartDamagePhase;
            GrabEscapeEvents.OnCameraEscape += StartEscapePhase;
            GrabEscapeEvents.OnCameraEnd += EndGrab;
        }

        private void OnDisable()
        {
            GrabEscapeEvents.OnCameraPull -= StartPullPhase;
            GrabEscapeEvents.OnCameraDamage -= StartDamagePhase;
            GrabEscapeEvents.OnCameraEscape -= StartEscapePhase;
            GrabEscapeEvents.OnCameraEnd -= EndGrab;
        }

        private void ResetGrabCameras()
        {
            if (vcamPull != null)
                vcamPull.Priority = 0;
            if (vcamDamage != null)
                vcamDamage.Priority = 0;
            if (vcamEscape != null)
                vcamEscape.Priority = 0;
        }

        public void StartPullPhase()
        {
            ResetGrabCameras();
            if (vcamPull != null)
                vcamPull.Priority = 20;
        }

        /// <summary>
        /// 電撃ダメージ用カメラへ切り替え、掴んだボスの <paramref name="grabberTarget"/> を追わせる。
        /// 追う先はシーンで固定せず毎回受け取る（本物と偽物のどちらが掴んでも、掴んだ側を映すため）。
        /// </summary>
        public void StartDamagePhase(Transform grabberTarget)
        {
            ResetGrabCameras();
            if (vcamDamage == null)
                return;

            if (grabberTarget == null)
                Debug.LogError($"{name}: 掴んだボスの追う位置が渡されませんでした");
            else
                vcamDamage.Target.TrackingTarget = grabberTarget;
            vcamDamage.Priority = 20;
        }

        public void StartEscapePhase()
        {
            ResetGrabCameras();
            if (vcamEscape != null)
                vcamEscape.Priority = 20;
        }

        public void EndGrab()
        {
            ResetGrabCameras();
        }
    }
}
