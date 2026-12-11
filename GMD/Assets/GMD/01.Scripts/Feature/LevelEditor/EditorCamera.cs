using UnityEngine;

/// <summary>
/// 에디터 카메라 이동(드래그)과 확대/축소(휠, 핀치). 바닥 아래나 스폰 왼쪽으로 멀리 가지 않게 범위를 제한합니다.
/// 입력 해석은 EditorController가 하고, 여기서는 움직이기만 합니다.
/// </summary>
[RequireComponent(typeof(Camera))]
public class EditorCamera : MonoBehaviour
{
    public float minSize = 3f;
    public float maxSize = 14f;
    public float defaultSize = 6f;
    [Tooltip("시작 위치. y는 바닥이 하단 툴바 바로 위에 보이도록 낮게 둡니다")]
    public Vector2 defaultPosition = new Vector2(8f, 2f);
    [Tooltip("화면 왼쪽 끝이 갈 수 있는 최소 x")]
    public float minLeftX = -12f;
    [Tooltip("하단 툴바 위로 보이는 영역의 아래쪽 끝이 갈 수 있는 최소 y (바닥 윗면 = 0)")]
    public float minBottomY = -3f;
    [Tooltip("하단 툴바가 화면 높이에서 차지하는 비율 (툴바 뒤로 바닥이 숨지 않게)")]
    [Range(0f, 0.5f)] public float bottomUiFraction = 0.27f;
    public float maxX = 5000f;
    public float maxY = 200f;

    public Camera Cam { get; private set; }

    void Awake()
    {
        Cam = GetComponent<Camera>();
        Cam.orthographic = true;
    }

    public void ResetView()
    {
        Cam.orthographicSize = defaultSize;
        SetPosition(defaultPosition);
    }

    public void Restore(Vector3 position, float size)
    {
        Cam.orthographicSize = Mathf.Clamp(size, minSize, maxSize);
        SetPosition(position);
    }

    /// <summary>화면에서 손가락/마우스가 움직인 만큼 반대로 카메라를 옮겨 화면이 따라오게 합니다.</summary>
    public void Pan(Vector2 screenDelta)
    {
        float worldPerPixel = Cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);
        SetPosition((Vector2)transform.position - screenDelta * worldPerPixel);
    }

    /// <summary>screenPoint 아래의 월드 위치를 고정한 채 확대/축소. factor &lt; 1이면 확대.</summary>
    public void ZoomAt(Vector2 screenPoint, float factor)
    {
        Vector2 before = ScreenToWorld(screenPoint);
        Cam.orthographicSize = Mathf.Clamp(Cam.orthographicSize * factor, minSize, maxSize);
        Vector2 after = ScreenToWorld(screenPoint);
        SetPosition((Vector2)transform.position + (before - after));
    }

    Vector2 ScreenToWorld(Vector2 screen)
    {
        return Cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -transform.position.z));
    }

    void SetPosition(Vector2 p)
    {
        float halfH = Cam.orthographicSize;
        float halfW = halfH * Cam.aspect;
        p.x = Mathf.Clamp(p.x, minLeftX + halfW, maxX);
        // 툴바 위로 보이는 영역의 아래 끝 = y - halfH + 화면 높이 * bottomUiFraction
        float minY = minBottomY + halfH - 2f * halfH * bottomUiFraction;
        p.y = Mathf.Clamp(p.y, minY, maxY);
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }
}
