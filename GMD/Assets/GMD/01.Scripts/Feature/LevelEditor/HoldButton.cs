using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 누르면 한 번 실행하고, 누르고 있으면 반복합니다 (이동 섹션 방향 버튼).
/// 누르고 뗄 때까지를 실행 취소 1번으로 묶을 수 있게 Pressed/Released를 알려 줍니다.
/// </summary>
[RequireComponent(typeof(Button))]
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float repeatDelay = 0.35f;
    public float repeatInterval = 0.08f;

    public event Action Pressed;
    public event Action Repeated;
    public event Action Released;

    Button button;
    bool held;
    float nextRepeat;

    void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!button.IsInteractable() || held) return;
        held = true;
        nextRepeat = Time.unscaledTime + repeatDelay;
        Pressed?.Invoke();
        Repeated?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData) => Release();
    public void OnPointerExit(PointerEventData eventData) => Release();
    void OnDisable() => Release();

    void Update()
    {
        if (!held) return;
        if (!button.IsInteractable()) { Release(); return; }
        if (Time.unscaledTime < nextRepeat) return;
        nextRepeat = Time.unscaledTime + repeatInterval;
        Repeated?.Invoke();
    }

    void Release()
    {
        if (!held) return;
        held = false;
        Released?.Invoke();
    }
}
