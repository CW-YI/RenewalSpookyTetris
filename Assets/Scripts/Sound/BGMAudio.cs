using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BGMAudio : MonoBehaviour
{
    private const float DefaultVolume = 0.5f;

    AudioSource audioSource;
    private void Awake()
    {
        if (!PlayerPrefs.HasKey("BGMSound")) PlayerPrefs.SetFloat("BGMSound", DefaultVolume);
        if (!PlayerPrefs.HasKey("SFXSound")) PlayerPrefs.SetFloat("SFXSound", DefaultVolume);

        audioSource = GetComponent<AudioSource>();
        audioSource.volume *= PlayerPrefs.GetFloat("BGMSound", DefaultVolume) * 2f;
    }
}
