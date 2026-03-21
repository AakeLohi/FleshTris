using System.Collections;
using UnityEngine;

[System.Serializable]
public class MusicTrack
{
    public string name;
    public AudioClip clip;
    [Range(0f, 2f)]
    public float baseVolume = 1f; // tweak loud clips here
}

public class MusicManager : MonoBehaviour
{
    [Header("Audio Sources")]
    public AudioSource musicSource;   // Plays music
    public AudioSource staticSource;  // Plays static noise

    [Header("Audio Filters (attach to the same GameObject as staticSource)")]
    public AudioReverbFilter staticReverb;
    public AudioDistortionFilter staticDistortion;

    [Header("Music Settings")]
    public MusicTrack[] musicTracks;   // Array of tracks with per-clip baseVolume
    public float fadeDuration = 1f;   // Time to fade in/out

    void Start()
    {
        if (musicTracks == null || musicTracks.Length == 0)
            return;

        if (staticSource != null)
        {
            staticSource.loop = true;
            staticSource.volume = 0f;
            staticSource.Play();
        }

        if (musicSource != null)
            musicSource.volume = 0f;

        StartCoroutine(RadioLoop());
    }

    private IEnumerator RadioLoop()
    {
        yield return new WaitForSeconds(Random.Range(5f, 15f));
        while (true)
        {
            // Pick a random track
            ResetAudioParameters();

            MusicTrack nextTrack = musicTracks[Random.Range(0, musicTracks.Length)];
            if (nextTrack == null || nextTrack.clip == null)
            {
                yield return null;
                continue;
            }

            musicSource.clip = nextTrack.clip;
            musicSource.Play();

            // Fade static out, music in
            // pass clip baseVolume so music fades to match static * baseVolume
            yield return StartCoroutine(Crossfade(staticSource, musicSource, nextTrack.baseVolume));

            // Play full track time (minus fade) or fixed delay
            float waitTime = nextTrack.clip.length - fadeDuration - Random.Range(0f, nextTrack.clip.length * 0.9f);
            waitTime = Mathf.Max(0.5f, waitTime);
            yield return new WaitForSeconds(waitTime);

            // Fade music out, static in
            // pass 1f so static matches music start volume without extra scaling
            yield return StartCoroutine(Crossfade(musicSource, staticSource, 1f));

            // Wait a short random time on static
            // While static audible, ResetAudioParameters will modify filter params
            yield return new WaitForSeconds(Random.Range(0.5f, 5f));
        }
    }

    // Randomize filter parameters only while static is audible.
    public void ResetAudioParameters()
    {
        if (musicSource == null)
            return;

        // Only change music while it is quiet to avoid audible jumps
        if (musicSource.volume < 0.1f)
        {
            musicSource.pitch = Random.Range(0.7f, 1.05f);
            // Do not override per-clip baseVolume here; baseVolume controls loudness
            musicSource.volume = Random.Range(0.2f, 0.75f);
        }

        if (staticSource != null)
        {
            staticSource.pitch = Random.Range(0.5f, 2f);
            staticSource.volume = Random.Range(0.1f, 0.75f);
        }

        if (staticReverb != null)
        {
            staticReverb.reverbLevel = Random.Range(-2000f, 0f);
            staticReverb.reflectionsLevel = Random.Range(-1000f, 500f);
            staticReverb.reflectionsDelay = Random.Range(0f, 0.06f);
            staticReverb.reverbDelay = Random.Range(0f, 0.1f);
            staticReverb.decayTime = Random.Range(0.3f, 2.8f);
            staticReverb.diffusion = Random.Range(20f, 100f);
            staticReverb.density = Random.Range(10f, 100f);
            staticReverb.room = Random.Range(-10000, 0);
            staticReverb.roomHF = Random.Range(-10000, 0);
        }

        if (staticDistortion != null)
        {
            staticDistortion.distortionLevel = Random.Range(0f, 0.75f);
        }
    }

    // Crossfade where 'toClipBase' scales the incoming final volume relative to outgoing's start volume.
    // Example: static at 0.8, music baseVolume 0.5 => music fades to 0.4.
    private IEnumerator Crossfade(AudioSource from, AudioSource to, float toClipBase)
    {
        if (from == null || to == null)
            yield break;

        if (!to.isPlaying)
            to.Play();
        if (!from.isPlaying)
            from.Play();

        float timer = 0f;
        float startFrom = from.volume;
        float startTo = to.volume;
        float targetTo = startFrom * toClipBase; // incoming matches outgoing start volume scaled by clip base

        // clamp reasonable range
        targetTo = Mathf.Clamp(targetTo, 0f, 1.5f);

        // ensure starting volume for 'to' is its current value (often 0)
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            float t = timer / fadeDuration;

            from.volume = Mathf.Lerp(startFrom, 0f, t);
            to.volume = Mathf.Lerp(startTo, targetTo, t);

            yield return null;
        }

        from.volume = 0f;
        to.volume = targetTo;

        from.Stop();
    }
}
