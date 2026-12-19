using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GameState { Ready, Playing, Dead, Cleared, Paused }

/// <summary>
/// InGame 씬의 레벨 컨트롤러.
/// 레벨 프리팹 생성, 게임 상태 관리, 사망 시 씬 재로드 없이 제자리 리셋, 클리어/일시정지 처리.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Level")]
    public LevelDatabase database;
    [Tooltip("레벨 선택 없이 InGame을 바로 열었을 때 쓸 레벨. 비우면 database의 첫 레벨")]
    public LevelData fallbackLevel;
    [Tooltip("레벨 프리팹이 생성될 부모")]
    public Transform levelRoot;

    [Header("Custom Level")]
    [Tooltip("커스텀 레벨의 오브젝트 ID → 프리팹")]
    public ObjectCatalog objectCatalog;
    [Tooltip("커스텀 레벨의 bgmIndex → 곡")]
    public BgmCatalog bgmCatalog;

    [Header("Scene References")]
    public Transform playerSpawner;
    public PlayerMovement player;
    public CameraFollow cameraFollow;
    public BgmPlayer bgm;
    public InGameUI ui;

    [Header("Tuning")]
    [Tooltip("사망 후 다시 시작하기까지 대기 시간 (초)")]
    public float respawnDelay = 0.5f;

    public GameState State { get; private set; } = GameState.Ready;
    /// <summary>공식 레벨일 때만 값이 있습니다. 커스텀 레벨이면 CurrentCustomLevel.</summary>
    public LevelData CurrentLevel { get; private set; }
    public CustomLevel CurrentCustomLevel { get; private set; }
    public PlayRoute Route { get; private set; } = PlayRoute.Official;
    public int Attempt { get; private set; }

    /// <summary>0~1 진행률 (스폰 지점 ~ FinishLine)</summary>
    public float Progress
    {
        get
        {
            float length = finishX - startX;
            if (length <= 0f) return 0f;
            return Mathf.Clamp01((player.transform.position.x - startX) / length);
        }
    }

    float startX;
    float finishX;
    SpeedType startSpeed = SpeedType.Normal;
    AudioClip bgmClip;
    Coroutine respawnRoutine;

    void OnEnable()
    {
        if (player) player.Died += OnPlayerDied;
        HitboxDisplay.Active = true;
    }

    void OnDisable()
    {
        if (player) player.Died -= OnPlayerDied;
        HitboxDisplay.Active = false;
    }

    void Start()
    {
        Time.timeScale = 1f;
        LoadLevel();
        StartAttempt();
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;
    }

    void Update()
    {
        // ESC (Android 뒤로가기 포함)로 일시정지 토글
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (State == GameState.Playing) Pause();
            else if (State == GameState.Paused) Resume();
        }

        if (State != GameState.Playing) return;

        ui.SetProgress(Progress);
        if (player.transform.position.x >= finishX) Clear();
    }

    void OnApplicationPause(bool paused)
    {
        // 기기에서 앱이 백그라운드로 가면 자동 일시정지 (에디터는 포커스만 잃어도 호출되므로 제외)
        if (Application.isEditor) return;
        if (paused && State == GameState.Playing) Pause();
    }

    void LoadLevel()
    {
        startX = playerSpawner.position.x;

        // 커스텀 레벨 / 에디터 테스트: JSON 데이터를 LevelBuilder로 조립
        if (GameSession.Route != PlayRoute.Official && GameSession.CustomLevel != null && objectCatalog != null)
        {
            Route = GameSession.Route;
            CurrentCustomLevel = GameSession.CustomLevel;
            finishX = LevelBuilder.Build(CurrentCustomLevel, objectCatalog, levelRoot);
            startSpeed = CurrentCustomLevel.StartSpeed;
            player.SetWorld(SimWorldBuilder.Build(levelRoot));
            bgmClip = bgmCatalog != null ? bgmCatalog.GetClip(CurrentCustomLevel.bgmIndex) : null;
            ui.SetLevelName(Route == PlayRoute.EditorTest ? $"{CurrentCustomLevel.name} (Test)" : CurrentCustomLevel.name);
            ui.SetExitLabel(Route == PlayRoute.EditorTest ? "Editor" : "Level Info");
            return;
        }

        Route = PlayRoute.Official;
        CurrentLevel = GameSession.SelectedLevel;
        if (CurrentLevel == null) CurrentLevel = fallbackLevel;
        if (CurrentLevel == null && database != null) CurrentLevel = database.Get(0);

        if (CurrentLevel != null && CurrentLevel.levelPrefab != null)
        {
            // 테스트용으로 LevelRoot에 놓아 둔 오브젝트는 지우고 선택된 레벨로 교체
            for (int i = levelRoot.childCount - 1; i >= 0; i--)
            {
                // Destroy는 프레임 끝에 지우므로 판정을 만들기 전에 먼저 끕니다.
                levelRoot.GetChild(i).gameObject.SetActive(false);
                Destroy(levelRoot.GetChild(i).gameObject);
            }
            Instantiate(CurrentLevel.levelPrefab, levelRoot);
        }

        startSpeed = CurrentLevel != null ? CurrentLevel.startSpeed : SpeedType.Normal;
        player.SetWorld(SimWorldBuilder.Build(levelRoot));
        bgmClip = CurrentLevel != null ? CurrentLevel.bgm : null;
        ui.SetLevelName(CurrentLevel != null ? CurrentLevel.levelName : "Test Level");

        var finish = levelRoot.GetComponentInChildren<FinishLine>();
        finishX = finish != null ? finish.X : startX + 100f;
        if (finish == null) Debug.LogWarning("[GameManager] 레벨에 FinishLine이 없어 100칸 지점을 골인으로 사용합니다.");
    }

    void StartAttempt()
    {
        if (respawnRoutine != null) StopCoroutine(respawnRoutine);
        respawnRoutine = null;
        Time.timeScale = 1f;

        Attempt++;
        player.ResetTo(playerSpawner.position, startSpeed);
        cameraFollow.Snap();
        if (bgm) bgm.PlayFromStart(bgmClip);

        ui.HidePanels();
        ui.SetAttempt(Attempt);
        ui.SetProgress(0f);
        State = GameState.Playing;
    }

    void OnPlayerDied()
    {
        if (State != GameState.Playing) return;

        State = GameState.Dead;
        player.Kill();
        if (bgm) bgm.Stop();
        SaveBestProgress(Progress);
        respawnRoutine = StartCoroutine(RespawnAfterDelay());
    }

    IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);
        respawnRoutine = null;
        StartAttempt();
    }

    void Clear()
    {
        State = GameState.Cleared;
        player.Stop();
        if (bgm) bgm.FadeOut(1f);
        SaveBestProgress(1f);
        ui.SetProgress(1f);
        ui.ShowClear(Attempt);
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
        if (bgm) bgm.Pause();
        ui.ShowPause(true);
    }

    public void Resume()
    {
        if (State != GameState.Paused) return;
        Time.timeScale = 1f;
        if (bgm) bgm.Resume();
        ui.ShowPause(false);
        State = GameState.Playing;
    }

    /// <summary>일시정지/클리어 패널의 다시하기</summary>
    public void Restart()
    {
        if (State == GameState.Paused || State == GameState.Cleared) StartAttempt();
    }

    /// <summary>일시정지/클리어 패널의 나가기. 들어온 경로로 돌아갑니다.</summary>
    public void ExitToLevelSelect()
    {
        switch (Route)
        {
            case PlayRoute.EditorTest: SceneChanger.GoEditor(); break;
            case PlayRoute.Custom: SceneChanger.GoCustom(); break;
            default: SceneChanger.GoLevelSelect(); break;
        }
    }

    /// <summary>에디터 테스트 플레이는 기록을 남기지 않습니다.</summary>
    void SaveBestProgress(float progress)
    {
        switch (Route)
        {
            case PlayRoute.Official: GameSession.SaveBestProgress(CurrentLevel, progress); break;
            case PlayRoute.Custom: GameSession.SaveCustomBestProgress(CurrentCustomLevel.id, progress); break;
        }
    }
}
