using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SFXAudio : MonoBehaviour
{
    private const float DefaultVolume = 0.5f;

    AudioSource audioSource;
    private void Awake()
    {
        if (!PlayerPrefs.HasKey("SFXSound")) PlayerPrefs.SetFloat("SFXSound", DefaultVolume);

        audioSource = GetComponent<AudioSource>();
        audioSource.volume *= PlayerPrefs.GetFloat("SFXSound", DefaultVolume) * 2f;
    }
}
