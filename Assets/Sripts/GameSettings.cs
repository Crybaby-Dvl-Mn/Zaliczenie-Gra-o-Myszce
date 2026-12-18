using UnityEngine;

/// <summary>
/// Globalne ustawienia gry oraz przelaczniki eksperymentalnych mechanik (zapisywane w PlayerPrefs).
/// </summary>
public static class GameSettings
{
    private const string KeyMasterVolume = "MR_MasterVolume";
    private const string KeyMouseSensitivity = "MR_MouseSensitivity";
    private const string KeyExpPebbles = "MR_ExpPebbles";
    private const string KeyExpStamina = "MR_ExpStamina";
    private const string KeyExpWatcherEyes = "MR_ExpWatcherEyes";

    private static bool loaded = false;
    private static float masterVolume = 1.0f;
    private static float mouseSensitivity = 3.0f;
    private static bool experimentalPebbles = true;
    private static bool experimentalStamina = true;
    private static bool experimentalWatcherEyes = true;

    public static float MasterVolume
    {
        get { EnsureLoaded(); return masterVolume; }
        set
        {
            masterVolume = Mathf.Clamp01(value);
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(KeyMasterVolume, masterVolume);
            PlayerPrefs.Save();
        }
    }

    public static float MouseSensitivity
    {
        get { EnsureLoaded(); return mouseSensitivity; }
        set
        {
            mouseSensitivity = Mathf.Clamp(value, 0.5f, 8.0f);
            PlayerPrefs.SetFloat(KeyMouseSensitivity, mouseSensitivity);
            PlayerPrefs.Save();
            ApplyToCameraRig();
        }
    }

    public static bool ExperimentalPebblesEnabled
    {
        get { EnsureLoaded(); return experimentalPebbles; }
        set
        {
            experimentalPebbles = value;
            PlayerPrefs.SetInt(KeyExpPebbles, experimentalPebbles ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool ExperimentalStaminaEnabled
    {
        get { EnsureLoaded(); return experimentalStamina; }
        set
        {
            experimentalStamina = value;
            PlayerPrefs.SetInt(KeyExpStamina, experimentalStamina ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool ExperimentalWatcherEyesEnabled
    {
        get { EnsureLoaded(); return experimentalWatcherEyes; }
        set
        {
            experimentalWatcherEyes = value;
            PlayerPrefs.SetInt(KeyExpWatcherEyes, experimentalWatcherEyes ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        masterVolume = PlayerPrefs.GetFloat(KeyMasterVolume, 1.0f);
        mouseSensitivity = PlayerPrefs.GetFloat(KeyMouseSensitivity, 3.0f);
        experimentalPebbles = PlayerPrefs.GetInt(KeyExpPebbles, 1) == 1;
        experimentalStamina = PlayerPrefs.GetInt(KeyExpStamina, 1) == 1;
        experimentalWatcherEyes = PlayerPrefs.GetInt(KeyExpWatcherEyes, 1) == 1;
        AudioListener.volume = masterVolume;
    }

    public static void ApplyToCameraRig()
    {
        EnsureLoaded();
        CameraRig rig = Object.FindFirstObjectByType<CameraRig>();
        if (rig != null)
        {
            rig.mouseSensitivity = mouseSensitivity;
        }
    }
}
