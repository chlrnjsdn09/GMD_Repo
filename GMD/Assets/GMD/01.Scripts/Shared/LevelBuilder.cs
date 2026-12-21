using UnityEngine;

/// <summary>
/// CustomLevel 데이터로 레벨을 조립합니다. 에디터와 InGame이 같은 함수를 써서
/// 에디터에서 보이는 것과 플레이가 항상 같습니다.
/// 좌표: 1칸 = 1유닛, 바닥 윗면 = y 0, 플레이어 스폰 = x 0.
/// </summary>
public static class LevelBuilder
{
    /// <summary>골인 = 가장 오른쪽 오브젝트 + 이만큼 (칸)</summary>
    public const float FinishOffset = 10f;
    /// <summary>오브젝트가 없거나 아주 짧은 레벨의 최소 골인 위치 (칸)</summary>
    public const float MinFinishX = 20f;
    public const float GroundLeft = -30f;
    /// <summary>골인 뒤로 깔 바닥 길이 (칸)</summary>
    public const float GroundTail = 40f;

    /// <summary>
    /// root 아래에 레벨 전체(바닥, 오브젝트, 골인)를 만듭니다. 기존 자식은 지웁니다.
    /// 카탈로그에 없는 ID는 건너뜁니다. 골인의 x를 돌려줍니다.
    /// </summary>
    public static float Build(CustomLevel level, ObjectCatalog catalog, Transform root)
    {
        Clear(root);
        float finishX = GetFinishX(level, catalog);

        if (catalog.groundPrefab != null) SpawnGround(catalog, root, GroundLeft, finishX + GroundTail);

        if (level != null)
        {
            foreach (var placed in level.objects)
            {
                if (catalog.Get(placed.id) == null)
                {
                    Debug.LogWarning($"[LevelBuilder] 카탈로그에 없는 오브젝트 ID {placed.id}는 건너뜁니다.");
                    continue;
                }
                Spawn(catalog, placed, root);
            }
        }

        if (catalog.finishPrefab != null)
        {
            var finish = Object.Instantiate(catalog.finishPrefab, root);
            finish.name = catalog.finishPrefab.name;
            finish.transform.localPosition = new Vector3(finishX, 0f, 0f);
        }
        return finishX;
    }

    /// <summary>오브젝트 하나를 만듭니다. 에디터의 설치/불러오기도 이 함수를 씁니다.</summary>
    public static GameObject Spawn(ObjectCatalog catalog, PlacedObject placed, Transform parent)
    {
        var entry = catalog.Get(placed.id);
        if (entry == null || entry.prefab == null) return null;
        var go = Object.Instantiate(entry.prefab, parent);
        go.name = entry.prefab.name;
        Apply(catalog, placed, go.transform);
        var lo = LevelObject.Ensure(go);
        lo.group = placed.group;
        lo.freeFly = placed.freeFly;
        return go;
    }

    /// <summary>데이터의 위치/각도를 오브젝트에 반영합니다. 회전 금지 오브젝트는 항상 0°.</summary>
    public static void Apply(ObjectCatalog catalog, PlacedObject placed, Transform t)
    {
        var entry = catalog.Get(placed.id);
        int rot = entry != null && entry.canRotate ? placed.rot : 0;
        t.localPosition = placed.WorldPosition;
        t.localRotation = Quaternion.Euler(0f, 0f, rot);
    }

    /// <summary>폭 1칸짜리 바닥 프리팹을 [left, right] 범위로 늘려 깝니다.</summary>
    public static GameObject SpawnGround(ObjectCatalog catalog, Transform parent, float left, float right)
    {
        var ground = Object.Instantiate(catalog.groundPrefab, parent);
        ground.name = catalog.groundPrefab.name;
        float width = Mathf.Max(1f, right - left);
        ground.transform.localPosition = new Vector3(left + width / 2f, 0f, 0f);
        var s = ground.transform.localScale;
        ground.transform.localScale = new Vector3(width, s.y, s.z);
        return ground;
    }

    public static float GetFinishX(CustomLevel level, ObjectCatalog catalog)
    {
        float maxX = 0f;
        if (level != null)
        {
            foreach (var placed in level.objects)
                if (catalog == null || catalog.Get(placed.id) != null)
                    maxX = Mathf.Max(maxX, placed.WorldPosition.x);
        }
        return Mathf.Max(MinFinishX, maxX + FinishOffset);
    }

    public static void Clear(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            // Destroy는 프레임 끝에 지우므로, 같은 프레임에 판정을 만들 때 섞이지 않게 먼저 끕니다.
            child.SetActive(false);
            if (Application.isPlaying) Object.Destroy(child);
            else Object.DestroyImmediate(child);
        }
    }
}
