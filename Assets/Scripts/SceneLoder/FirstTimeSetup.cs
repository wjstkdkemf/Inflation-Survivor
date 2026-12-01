using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class FirstTimeSetup : MonoBehaviour
{
    private const string FirstTimeKey = "HasOpenedBefore";
    [SerializeField] private GameObject GameManager;
    public AudioMixer Mixer;
    public void Start()
    {
        AudioSettings.ApplySavedVolumes(Mixer);

        if (Application.isMobilePlatform)
        {
            return;
        }

        Resolution[] resolutions = Screen.resolutions;
        if (resolutions == null || resolutions.Length == 0)
            return;
        
        int defaultResolutionIndex = resolutions.Length - 1; 

        int savedResIndex = PlayerPrefs.GetInt("ResolutionPreference", defaultResolutionIndex);
        int savedFullScreenInt = PlayerPrefs.GetInt("FullscreenPreference", 1);
        bool isFullScreen = savedFullScreenInt == 1; 

        if (savedResIndex < 0 || savedResIndex >= resolutions.Length)
        {
            savedResIndex = defaultResolutionIndex;
        }

        Screen.SetResolution(resolutions[savedResIndex].width, resolutions[savedResIndex].height, isFullScreen);
        
        Debug.Log("게임 부팅 완료: 저장된 해상도 및 오디오 적용됨");
    }
    private void RunFirstTimeSetup()
    {
        GameManager.GetComponent<CharacterSelectionManager>().ResetCharacters();
        GameManager.GetComponent<PowerUpManager>().RefundPowerUp();
        GameManager.GetComponent<StageSelection>().ResetStages();
    }
}
