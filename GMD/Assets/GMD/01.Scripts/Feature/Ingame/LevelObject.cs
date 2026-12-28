using UnityEngine;

/// <summary>
/// 레벨에 놓인 오브젝트의 시뮬레이션 정보. 포탈, 오브, 패드 프리팹에는 종류(type)와 판정(hitbox)이 들어 있고,
/// LevelBuilder가 생성할 때 저장 파일의 그룹 번호(group)를 넣습니다 (블록, 가시에는 자동으로 붙음).
/// SimWorldBuilder가 이 정보로 SimWorld를 만듭니다.
/// </summary>
public class LevelObject : MonoBehaviour
{
    [Tooltip("None이면 일반 오브젝트 (블록, 가시). 판정은 Solid/Hazard 레이어 콜라이더에서 읽습니다.")]
    public InteractableType type;
    [Tooltip("포탈, 오브, 패드의 발동 판정")]
    public BoxCollider2D hitbox;
    [Tooltip("저장 파일의 그룹 번호 (LevelBuilder가 넣음)")]
    public int group;
    [Tooltip("쉽, UFO, 웨이브, 스윙 포탈: 켜면 천장·바닥 경계를 만들지 않음 (저장 파일의 freeFly)")]
    public bool freeFly;

    /// <summary>천장·바닥 경계 옵션을 쓰는 포탈인지 (쉽·볼·UFO·웨이브·스파이더·스윙 포탈)</summary>
    public static bool HasBorderOption(InteractableType type)
    {
        GameMode mode;
        if (type == InteractableType.PortalDualOn) return true;
        return InteractableTypes.TryGetMode(type, out mode) && PlayerSim.IsBorderMode(mode);
    }

    public static LevelObject Ensure(GameObject go)
    {
        var lo = go.GetComponent<LevelObject>();
        return lo != null ? lo : go.AddComponent<LevelObject>();
    }
}
