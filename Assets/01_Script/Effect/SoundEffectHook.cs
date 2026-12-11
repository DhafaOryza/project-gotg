using UnityEngine;

public class SoundEffectHook : MonoBehaviour
{
    [SerializeField] private AudioClip soundEffect;

    public void PlaySoundEffect()
    {
        if (soundEffect != null)
        {
            AudioSource.PlayClipAtPoint(soundEffect, transform.position);
        }
    }

    public void PlaySoundEffect(AudioClip clip)
    {
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }
}
