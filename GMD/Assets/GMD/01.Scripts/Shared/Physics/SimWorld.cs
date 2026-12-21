using System;
using System.Collections.Generic;
using UnityEngine;

public enum SimLayer { Solid, Hazard, Interactable }

/// <summary>시뮬레이션이 보는 레벨 오브젝트 하나 (판정 모양 + 종류 + 그룹)</summary>
public class SimObject
{
    public int index;
    public SimLayer layer;
    /// <summary>회전을 포함한 판정 모양</summary>
    public Obb shape;
    /// <summary>shape를 감싸는 축 정렬 상자 (검색용. 블록은 이것이 곧 판정)</summary>
    public Aabb bounds;
    public InteractableType type;
    /// <summary>오브젝트 회전 (도, 반시계). 대시 오브 방향 등에 씁니다.</summary>
    public float angle;
    /// <summary>토글 오브로 켜고 끄는 그룹. 0이면 그룹 없음</summary>
    public int group;
    /// <summary>토글 오브가 켜고 끌 그룹, 텔레포트 입구와 출구를 잇는 번호. 0이면 없음</summary>
    public int link;
    /// <summary>모드 포탈의 경계 끄기(자유 비행) 옵션: true면 천장·바닥 경계를 만들지 않습니다.</summary>
    public bool freeFly;
    /// <summary>화면 오브젝트 (없어도 됨)</summary>
    public GameObject view;

    internal int stamp;

    public InteractableKind Kind => InteractableTypes.KindOf(type);
}

/// <summary>
/// 시뮬레이션용 레벨 판정 모음. Unity 물리를 쓰지 않는 순수 C# 클래스라 테스트에서 그대로 만들 수 있습니다.
/// 오브젝트는 4블록 칸 단위 격자에 넣어 플레이어 근처만 검색합니다.
/// </summary>
public class SimWorld
{
    const float CellSize = 4f;

    readonly List<SimObject> objects = new List<SimObject>();
    readonly Dictionary<long, List<SimObject>> cells = new Dictionary<long, List<SimObject>>();
    readonly Dictionary<int, bool> groupEnabled = new Dictionary<int, bool>();
    readonly List<SimObject> scratch = new List<SimObject>();
    int stamp;

    /// <summary>토글 오브로 그룹 상태가 바뀌면 (그룹, 켜짐)</summary>
    public event Action<int, bool> GroupChanged;

    public IReadOnlyList<SimObject> Objects => objects;

    public SimObject AddSolid(Aabb box, int group = 0, GameObject view = null)
    {
        var shape = new Obb(box.Center, box.Size, 0f);
        return Add(new SimObject { layer = SimLayer.Solid, shape = shape, bounds = box, group = group, view = view });
    }

    public SimObject AddHazard(Obb shape, int group = 0, GameObject view = null)
    {
        return Add(new SimObject { layer = SimLayer.Hazard, shape = shape, bounds = shape.Bounds, group = group, view = view });
    }

    public SimObject AddInteractable(InteractableType type, Obb shape, float angle, int group = 0, int link = 0, GameObject view = null)
    {
        return Add(new SimObject
        {
            layer = SimLayer.Interactable, type = type, shape = shape, bounds = shape.Bounds,
            angle = angle, group = group, link = link, view = view,
        });
    }

    SimObject Add(SimObject o)
    {
        o.index = objects.Count;
        objects.Add(o);
        if (o.group != 0 && !groupEnabled.ContainsKey(o.group)) groupEnabled[o.group] = true;

        int x0 = Cell(o.bounds.xMin), x1 = Cell(o.bounds.xMax);
        int y0 = Cell(o.bounds.yMin), y1 = Cell(o.bounds.yMax);
        for (int cx = x0; cx <= x1; cx++)
        for (int cy = y0; cy <= y1; cy++)
        {
            long key = Key(cx, cy);
            List<SimObject> list;
            if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<SimObject>();
            list.Add(o);
        }
        return o;
    }

    public bool IsEnabled(SimObject o)
    {
        bool on;
        return o.group == 0 || !groupEnabled.TryGetValue(o.group, out on) || on;
    }

    /// <summary>area와 겹칠 수 있는(경계 상자가 겹치는) 켜진 오브젝트를 results에 넣습니다.</summary>
    public void Query(Aabb area, SimLayer layer, List<SimObject> results)
    {
        results.Clear();
        stamp++;
        int x0 = Cell(area.xMin), x1 = Cell(area.xMax);
        int y0 = Cell(area.yMin), y1 = Cell(area.yMax);
        for (int cx = x0; cx <= x1; cx++)
        for (int cy = y0; cy <= y1; cy++)
        {
            List<SimObject> list;
            if (!cells.TryGetValue(Key(cx, cy), out list)) continue;
            foreach (var o in list)
            {
                if (o.stamp == stamp || o.layer != layer) continue;
                o.stamp = stamp;
                if (IsEnabled(o) && o.bounds.Overlaps(area)) results.Add(o);
            }
        }
    }

    /// <summary>box와 실제로 겹치는 오브젝트가 있는지 (회전한 가시는 회전한 모양으로)</summary>
    public bool AnyOverlap(SimLayer layer, Aabb box, float eps)
    {
        Query(box, layer, scratch);
        foreach (var o in scratch)
            if (o.shape.Overlaps(box, eps)) return true;
        return false;
    }

    public void ToggleGroup(int group)
    {
        if (group == 0) return;
        bool on;
        if (!groupEnabled.TryGetValue(group, out on)) on = true;
        SetGroup(group, !on);
    }

    public void SetGroup(int group, bool enabled)
    {
        if (group == 0) return;
        bool on;
        if (groupEnabled.TryGetValue(group, out on) && on == enabled) return;
        groupEnabled[group] = enabled;
        GroupChanged?.Invoke(group, enabled);
    }

    /// <summary>재시작할 때 모든 그룹을 켭니다.</summary>
    public void ResetGroups()
    {
        var keys = new List<int>(groupEnabled.Keys);
        foreach (int g in keys) SetGroup(g, true);
    }

    /// <summary>같은 번호(link)를 가진 텔레포트 출구. 여러 개면 가장 왼쪽</summary>
    public SimObject FindTeleportExit(int link)
    {
        SimObject best = null;
        foreach (var o in objects)
        {
            if (o.type != InteractableType.PortalTeleportOut || o.link != link || !IsEnabled(o)) continue;
            if (best == null || o.shape.center.x < best.shape.center.x) best = o;
        }
        return best;
    }

    static int Cell(float v) => Mathf.FloorToInt(v / CellSize);
    static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;
}
