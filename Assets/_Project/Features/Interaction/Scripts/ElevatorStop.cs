using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// エレベータの1つの階の乗り場。近づくと「エレベータに乗る」を出し、キーで行き先の選択を始める。
    /// <see cref="Elevator"/> が止まる階ごとに実行時に作るので、シーンには置かない。
    /// </summary>
    public sealed class ElevatorStop : ProximityInteractor
    {
        private Elevator _elevator;
        private int _floor;

        /// <summary>エレベータの子に、その階の乗り場を作る。位置と大きさはエレベータのローカル座標。</summary>
        public static void Create(Elevator elevator, int floor, Vector3 center, Vector3 size)
        {
            var go = new GameObject($"ElevatorStop_{floor}");
            go.transform.SetParent(elevator.transform, false);
            go.transform.localPosition = center;
            var zone = go.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = size;
            var stop = go.AddComponent<ElevatorStop>();
            stop._elevator = elevator;
            stop._floor = floor;
        }

        // 敵に追われている間は、扉と同じく逃げ道に使わせない
        protected override bool HasTarget =>
            _elevator != null && !(SessionState.Current?.GameMode.IsPursued ?? false);

        protected override string ActionLabel => "エレベータに乗る";

        protected override void Perform() => _elevator.Board(_floor);
    }
}
