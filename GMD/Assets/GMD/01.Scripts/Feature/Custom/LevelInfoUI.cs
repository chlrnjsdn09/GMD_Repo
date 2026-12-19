using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 레벨 정보: 이름 변경, BGM 선택, 시작 배속 선택. 편집(→ 05.Editor), 플레이(→ 03.InGame), 삭제, 뒤로.
/// 이름, BGM, 시작 배속은 바꾸는 즉시 저장합니다.
/// </summary>
public class LevelInfoUI : MonoBehaviour
{
    [HideInInspector] public CustomMenuUI menu;

    public BgmCatalog bgmCatalog;

    [Header("UI")]
    public TMP_InputField nameInput;
    public TMP_Text bgmText;
    public Button bgmPrevButton;
    public Button bgmNextButton;
    public TMP_Text speedText;
    public Button speedPrevButton;
    public Button speedNextButton;
    public TMP_Text statsText;
    public Button editButton;
    public Button playButton;
    public Button deleteButton;
    public Button backButton;

    CustomLevel level;

    void Awake()
    {
        if (nameInput) nameInput.onEndEdit.AddListener(OnNameEdited);
        if (bgmPrevButton) bgmPrevButton.onClick.AddListener(() => ChangeBgm(-1));
        if (bgmNextButton) bgmNextButton.onClick.AddListener(() => ChangeBgm(1));
        if (speedPrevButton) speedPrevButton.onClick.AddListener(() => ChangeSpeed(-1));
        if (speedNextButton) speedNextButton.onClick.AddListener(() => ChangeSpeed(1));
        if (editButton) editButton.onClick.AddListener(Edit);
        if (playButton) playButton.onClick.AddListener(Play);
        if (deleteButton) deleteButton.onClick.AddListener(AskDelete);
        if (backButton) backButton.onClick.AddListener(() => menu.ShowList());
    }

    public void Show(CustomLevel target)
    {
        level = target;
        if (nameInput) nameInput.SetTextWithoutNotify(level.name);
        Refresh();
    }

    void Refresh()
    {
        if (bgmText) bgmText.text = "BGM: " + (bgmCatalog != null ? bgmCatalog.GetName(level.bgmIndex) : "None");
        int trackCount = bgmCatalog != null ? bgmCatalog.Count : 0;
        if (bgmPrevButton) bgmPrevButton.interactable = trackCount > 1;
        if (bgmNextButton) bgmNextButton.interactable = trackCount > 1;
        if (speedText) speedText.text = $"Start Speed: {SpeedLabels.Of(level.StartSpeed)}";
        if (speedPrevButton) speedPrevButton.interactable = level.StartSpeed > SpeedType.Half;
        if (speedNextButton) speedNextButton.interactable = level.StartSpeed < SpeedType.Quadruple;
        if (statsText)
        {
            int best = Mathf.FloorToInt(GameSession.GetCustomBestProgress(level.id) * 100f);
            statsText.text = $"{level.objects.Count} objects  ·  Best {best}%";
        }
    }

    void OnNameEdited(string value)
    {
        value = value.Trim();
        if (string.IsNullOrEmpty(value) || value == level.name)
        {
            nameInput.SetTextWithoutNotify(level.name);
            return;
        }
        level.name = value;
        LevelStorage.Save(level);
    }

    void ChangeBgm(int delta)
    {
        int count = bgmCatalog != null ? bgmCatalog.Count : 0;
        if (count == 0) return;
        level.bgmIndex = ((level.bgmIndex + delta) % count + count) % count;
        LevelStorage.Save(level);
        Refresh();
    }

    void ChangeSpeed(int delta)
    {
        int next = Mathf.Clamp((int)level.StartSpeed + delta, (int)SpeedType.Half, (int)SpeedType.Quadruple);
        if (next == (int)level.StartSpeed) return;
        level.StartSpeed = (SpeedType)next;
        LevelStorage.Save(level);
        Refresh();
    }

    void Edit()
    {
        CommitName();
        GameSession.CustomLevelId = level.id;
        GameSession.ClearEditorCamera();
        SceneChanger.GoEditor();
    }

    void Play()
    {
        CommitName();
        GameSession.SelectCustom(level, PlayRoute.Custom);
        SceneChanger.GoInGame();
    }

    void AskDelete()
    {
        menu.confirmDialog.Show($"Delete \"{level.name}\"?\nThis cannot be undone.",
            ("Delete", () =>
            {
                LevelStorage.Delete(level.id);
                menu.ShowList();
            }),
            ("Cancel", null));
    }

    /// <summary>입력 중인 이름을 확정 (포커스를 잃기 전에 버튼을 누른 경우)</summary>
    void CommitName()
    {
        if (nameInput) OnNameEdited(nameInput.text);
    }
}
