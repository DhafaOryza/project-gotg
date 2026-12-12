using UnityEngine;

public class SoundEffectHook : MonoBehaviour
{
    public void PlaySoundEffect(AudioClip clip)
    {
        if (clip == null)
        {
            Debug.LogWarning("[SoundEffectHook] AudioClip is null. Cannot play sound effect.");
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
            audioManager.PlaySfx(clip);
        else
            Debug.LogWarning("[SoundEffectHook] AudioManager instance not found.");
    }

    public void PlaySoundEffectAtPoint(AudioClip clip)
    {
        if (clip == null)
        {
            Debug.LogWarning("[SoundEffectHook] AudioClip is null. Cannot play sound effect.");
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
            audioManager.PlaySfxAtPoint(clip, transform.position);
        else
            Debug.LogWarning("[SoundEffectHook] AudioManager instance not found.");
    }
}
