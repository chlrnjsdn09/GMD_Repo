using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 오브젝트 ID → 프리팹, 아이콘, 이름, 카테고리, 회전 가능 여부, 선택 크기.
/// 한 번 정한 ID는 바꾸거나 재사용하지 않습니다 (저장된 레벨이 다른 오브젝트로 바뀌기 때문).
/// 오브젝트를 한 줄 추가하면 에디터 설치 섹션의 버튼과 카테고리 탭이 자동으로 생깁니다.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Object Catalog", fileName = "ObjectCatalog")]
public class ObjectCatalog : ScriptableObject
{
    [Serializable]
    public class Category
    {
        public int id;
        public string name;
        public Sprite icon;
    }

    [Serializable]
    public class Entry
    {
        public int id;
        public string name;
        public int categoryId;
        public GameObject prefab;
        [Tooltip("비우면 프리팹의 첫 SpriteRenderer 그림을 씁니다")]
        public Sprite icon;
        [Tooltip("블록처럼 단방향 판정이 있는 오브젝트는 회전 금지")]
        public bool canRotate;
        [Tooltip("에디터에서 클릭으로 고를 때 쓰는 크기 (칸)")]
        public Vector2 selectSize = Vector2.one;
    }

    public List<Category> categories = new List<Category>();
    public List<Entry> objects = new List<Entry>();

    [Header("Level Parts (사용자가 놓지 않는 것)")]
    [Tooltip("가장 오른쪽 오브젝트 + finishOffset칸에 자동으로 놓이는 골인")]
    public GameObject finishPrefab;
    [Tooltip("폭 1칸짜리 바닥. LevelBuilder가 가로로 늘려 씁니다")]
    public GameObject groundPrefab;

    Dictionary<int, Entry> lookup;

    public Entry Get(int id)
    {
        if (lookup == null || lookup.Count != objects.Count)
        {
            lookup = new Dictionary<int, Entry>();
            foreach (var e in objects)
                if (e != null && !lookup.ContainsKey(e.id)) lookup.Add(e.id, e);
        }
        Entry entry;
        return lookup.TryGetValue(id, out entry) ? entry : null;
    }

    public Category GetCategory(int id)
    {
        foreach (var c in categories)
            if (c.id == id) return c;
        return null;
    }

    public Sprite GetIcon(Entry entry)
    {
        if (entry == null) return null;
        if (entry.icon != null) return entry.icon;
        var sr = entry.prefab != null ? entry.prefab.GetComponentInChildren<SpriteRenderer>() : null;
        return sr != null ? sr.sprite : null;
    }

    void OnValidate()
    {
        lookup = null;
    }
}
