using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 선택된 오브젝트 하나와 선택 표시(색 바꾸기). 겹친 곳을 다시 누르면 그 아래 오브젝트로 차례로 넘어갑니다.
/// 이동 섹션과 삭제 섹션이 같은 선택을 씁니다.
/// </summary>
public class EditorSelection : MonoBehaviour
{
    public Color highlightColor = new Color(0.35f, 1f, 0.45f, 1f);

    public PlacedObject Selected { get; private set; }
    public event Action Changed;

    readonly Dictionary<SpriteRenderer, Color> originalColors = new Dictionary<SpriteRenderer, Color>();
    GameObject highlighted;
    EditorController editor;

    public void Init(EditorController owner)
    {
        editor = owner;
    }

    public void Select(PlacedObject target)
    {
        if (Selected == target) { RefreshHighlight(); return; }
        Selected = target;
        RefreshHighlight();
        Changed?.Invoke();
    }

    public void Clear() => Select(null);

    /// <summary>
    /// hits(누른 위치의 오브젝트들) 중에서 선택. 이미 그중 하나가 선택돼 있으면 다음 것으로 넘어갑니다.
    /// 빈 곳이면 선택을 풉니다.
    /// </summary>
    public void SelectCycle(List<PlacedObject> hits)
    {
        if (hits.Count == 0) { Clear(); return; }
        int index = hits.IndexOf(Selected);
        Select(hits[(index + 1) % hits.Count]);
    }

    /// <summary>선택된 오브젝트의 화면 오브젝트가 바뀌었을 때(실행 취소로 다시 생성 등) 표시를 다시 입힙니다.</summary>
    public void RefreshHighlight()
    {
        RestoreColors();
        if (Selected == null) return;
        highlighted = editor.GetInstance(Selected);
        if (highlighted == null) return;
        foreach (var sr in highlighted.GetComponentsInChildren<SpriteRenderer>())
        {
            originalColors[sr] = sr.color;
            sr.color = Color.Lerp(sr.color, highlightColor, 0.65f);
        }
    }

    void RestoreColors()
    {
        foreach (var pair in originalColors)
            if (pair.Key != null) pair.Key.color = pair.Value;
        originalColors.Clear();
        highlighted = null;
    }
}
