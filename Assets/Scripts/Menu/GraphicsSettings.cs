using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GraphicsSettings : MonoBehaviour
{
    public TMP_Dropdown resolutionDropDown;
    public Toggle fullScreenToggle;

    Resolution[] resolutions;
    // Start is called before the first frame update
    void Start()
    {
        if (Application.isMobilePlatform)
        {
            if (resolutionDropDown != null)
                resolutionDropDown.gameObject.SetActive(false);

            if (fullScreenToggle != null)
                fullScreenToggle.gameObject.SetActive(false);

            return;
        }
        resolutions = Screen.resolutions;

        bool isFullScreen = PlayerPrefs.GetInt("FullscreenPreference", 1) == 1;
        if (fullScreenToggle != null)
            fullScreenToggle.SetIsOnWithoutNotify(isFullScreen);

        if (resolutions == null || resolutions.Length == 0)
        {
            if (resolutionDropDown != null)
            {
                resolutionDropDown.ClearOptions();
                resolutionDropDown.interactable = false;
            }
            return;
        }

        List<string> options = new List<string>();
        int defaultResolutionIndex = 0;

        for (int i = 0; i < resolutions.Length; i++)
        {
            string option = resolutions[i].width + " x " + resolutions[i].height;
            options.Add(option);

            if (resolutions[i].width == Screen.currentResolution.width &&
                resolutions[i].height == Screen.currentResolution.height)
            {
                defaultResolutionIndex = i;
            }
        }
        int savedResIndex = PlayerPrefs.GetInt("ResolutionPreference", defaultResolutionIndex);
        if (savedResIndex < 0 || savedResIndex >= resolutions.Length)
            savedResIndex = defaultResolutionIndex;

        if (resolutionDropDown != null)
        {
            resolutionDropDown.ClearOptions();
            resolutionDropDown.AddOptions(options);
            resolutionDropDown.SetValueWithoutNotify(savedResIndex);
            resolutionDropDown.RefreshShownValue();
        }
        Resolution selected = resolutions[savedResIndex];
        Screen.SetResolution(selected.width, selected.height, isFullScreen);

    }

    public void SetResolution(int resolutionIndex)
    {
        if (Application.isMobilePlatform || resolutions == null ||
            resolutionIndex < 0 || resolutionIndex >= resolutions.Length)
            return;

        Resolution resolution = resolutions[resolutionIndex];

        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreen);

        PlayerPrefs.SetInt("ResolutionPreference", resolutionIndex);
    }
    public void SetQuality(int QualityIndex)
    {

        QualitySettings.SetQualityLevel(QualityIndex);

    }

    public void SetFullScreen(bool isFullScreen)
    {
        if (Application.isMobilePlatform) return;

        Screen.fullScreen = isFullScreen;

        PlayerPrefs.SetInt("FullscreenPreference", isFullScreen ? 1 : 0);
    }
}
