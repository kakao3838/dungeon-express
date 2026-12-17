using UnityEngine;
using UnityEngine.UI;

public enum GameWeather
{
    Sunny,Cloudy,Rainy
}

public class EnvironmentIcon : MonoBehaviour
{
    [SerializeField] Image targetImage;
    [SerializeField] Sprite sunSprite;
    [SerializeField] Sprite cloudSprite;
    [SerializeField] Sprite rainSprite;
    [SerializeField] GameWeather defaultWeather = GameWeather.Sunny;

    void Awake()
    {
        if (targetImage == null)
            targetImage = GetComponent<Image>();

        SetWeather(defaultWeather);
    }

    public void SetWeather(GameWeather weather)
    {
        if (targetImage == null) return;

        switch (weather)
        {
            case GameWeather.Cloudy:
                targetImage.sprite = cloudSprite;
                break;
            case GameWeather.Rainy:
                targetImage.sprite = rainSprite;
                break;
            default:
                targetImage.sprite = sunSprite;
                break;
        }
    }
}