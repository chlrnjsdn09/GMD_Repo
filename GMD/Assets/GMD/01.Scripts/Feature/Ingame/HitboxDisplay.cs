using System;
using UnityEngine;

/// <summary>
/// 히트박스 표시 켜짐 상태. PlayerPrefs에 저장해 재시도, 다른 레벨, 재실행 후에도 유지합니다.
/// 실제로 그리는 건 Visible && Active일 때뿐입니다 (Active는 InGame의 GameManager가 켭니다).
/// </summary>
public static class HitboxDisplay
{
    const string PrefsKey = "GMD.ShowHitboxes";

    static bool loaded;
    static bool visible;
    static bool active;

    /// <summary>표시 상태가 바뀌면 (Visible && Active) 값을 알려줍니다.</summary>
    public static event Action<bool> Changed;

    /// <summary>사용자가 켜 둔 상태 (저장값)</summary>
    public static bool Visible
    {
        get
        {
            if (!loaded)
            {
                visible = PlayerPrefs.GetInt(PrefsKey, 0) == 1;
                loaded = true;
            }
            return visible;
        }
        set
        {
            if (Visible == value) return;
            visible = value;
            PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke(ShouldDraw);
        }
    }

    /// <summary>히트박스를 그려도 되는 씬인지. 레벨 에디터 화면에는 같은 프리팹이 있어도 그리지 않습니다.</summary>
    public static bool Active
    {
        get => active;
        set
        {
            if (active == value) return;
            active = value;
            Changed?.Invoke(ShouldDraw);
        }
    }

    public static bool ShouldDraw => Visible && Active;

    public static void Toggle() => Visible = !Visible;
}
