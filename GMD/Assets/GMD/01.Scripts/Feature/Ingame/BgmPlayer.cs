using System.Collections;
using UnityEngine;

/// <summary>
/// 박자 싱크 없이 BGM만 재생합니다. 시작/리셋 시 처음부터, 일시정지 연동, 클리어 시 페이드아웃.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BgmPlayer : MonoBehaviour
{
    [Range(0f, 1f)] public float volume = 0.8f;

    AudioSource source;
    Coroutine fadeRoutine;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true; // 곡이 레벨보다 짧아도 끊기지 않게
    }

    public void PlayFromStart(AudioClip clip)
    {
        StopFade();
        source.Stop();
        source.volume = volume;
        source.clip = clip;
        if (clip == null) return;
        source.time = 0f;
        source.Play();
    }

    public void Stop()
    {
        StopFade();
        source.Stop();
    }

    public void Pause() => source.Pause();
    public void Resume() => source.UnPause();

    public void FadeOut(float duration)
    {
        StopFade();
        if (!source.isPlaying) return;
        fadeRoutine = StartCoroutine(FadeOutRoutine(duration));
    }

    IEnumerator FadeOutRoutine(float duration)
    {
        float start = source.volume;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            source.volume = Mathf.Lerp(start, 0f, t / duration);
            yield return null;
        }
        source.Stop();
        source.volume = volume;
        fadeRoutine = null;
    }

    void StopFade()
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = null;
    }
}
