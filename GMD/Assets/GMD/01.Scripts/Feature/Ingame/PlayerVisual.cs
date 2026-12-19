using UnityEngine;

/// <summary>
/// 모드별 그림 전환과 회전 연출. spriteRoot에 붙입니다. 판정에는 영향이 없습니다.
/// 중력이 반전되면 그림을 위아래로 뒤집고(scale y = -1), 각도는 중력 기준으로 계산해 뒤집힌 그림에서도 맞게 보입니다.
/// </summary>
public class PlayerVisual : MonoBehaviour
{
    [Tooltip("GameMode 순서: Cube, Ship, Ball, Wave, Ufo, Robot, Spider, Swing. 비어 있으면 Cube 그림을 씁니다.")]
    public GameObject[] modeVisuals = new GameObject[8];

    [Tooltip("큐브 공중 회전 속도 (도/초). 음수면 시계 방향")]
    public float airSpinSpeed = -430f;
    public float landSnapSpeed = 1080f;
    [Tooltip("쉽, 스윙 기울기가 따라가는 속도 (도/초)")]
    public float tiltSpeed = 720f;
    [Tooltip("볼 반지름 (굴러가는 속도 계산용, 블록)")]
    public float ballRadius = 0.5f;

    int shownMode = -1;
    float angle;

    public void ResetVisual()
    {
        angle = 0f;
        shownMode = -1;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    public void UpdateVisual(PlayerSim sim, float dt)
    {
        ShowMode(sim.Mode);
        transform.localScale = new Vector3(1f, sim.G, 1f);

        // 중력 기준 이동 방향 (뒤집힌 그림 안에서의 각도)
        Vector2 d = sim.LastDelta;
        float relAngle = d.x > 1e-6f ? Mathf.Atan2(d.y * sim.G, d.x) * Mathf.Rad2Deg : 0f;

        switch (sim.Mode)
        {
            case GameMode.Cube:
                if (sim.Grounded) angle = Mathf.MoveTowardsAngle(angle, Mathf.Round(angle / 90f) * 90f, landSnapSpeed * dt);
                else angle += airSpinSpeed * dt;
                break;
            case GameMode.Ship:
            case GameMode.Wave:
                if (sim.IsDashing) relAngle = sim.DashAngle * sim.G;
                angle = sim.Mode == GameMode.Wave ? relAngle : Mathf.MoveTowardsAngle(angle, relAngle, tiltSpeed * dt);
                break;
            case GameMode.Ball:
                float speed = sim.Table.speedBlocksPerSecond[sim.Table.SpeedIndex(sim.Speed)];
                angle -= speed / ballRadius * Mathf.Rad2Deg * dt;
                break;
            case GameMode.Swing:
                angle = Mathf.MoveTowardsAngle(angle, Mathf.Clamp(relAngle * 0.5f, -30f, 30f), tiltSpeed * dt);
                break;
            default:
                angle = Mathf.MoveTowardsAngle(angle, 0f, landSnapSpeed * dt);
                break;
        }
        angle = Mathf.Repeat(angle + 180f, 360f) - 180f;
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    void ShowMode(GameMode mode)
    {
        int index = (int)mode;
        if (index == shownMode || modeVisuals == null || modeVisuals.Length == 0) return;
        shownMode = index;
        var target = index < modeVisuals.Length && modeVisuals[index] != null ? modeVisuals[index] : modeVisuals[0];
        for (int i = 0; i < modeVisuals.Length; i++)
            if (modeVisuals[i] != null) modeVisuals[i].SetActive(modeVisuals[i] == target);
        angle = 0f;
    }
}
