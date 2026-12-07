using UnityEngine;

public class OverloadPanel : MonoBehaviour
{
    [SerializeField] private FallingContainer container;

    [Header("Overload Audio")]
    [SerializeField] private AudioSource overloadAudioSource;
    [SerializeField] private AudioClip overloadSound;

    private bool isOverloaded;

    public bool CanOverload => !isOverloaded && container != null;

    public void Overload()
    {
        if (!CanOverload)
            return;

        isOverloaded = true;

        if (overloadAudioSource != null && overloadSound != null)
        {
            overloadAudioSource.PlayOneShot(overloadSound);
        }

        container.Release();
    }
}