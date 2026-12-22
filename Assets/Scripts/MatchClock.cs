using UnityEngine;
using UnityEngine.UI;

// Simple match clock: counts up from 00:00, exposes score text.
public class MatchClock : MonoBehaviour
{
    public Text clockText;
    public Text scoreText;
    public float secondsPerGameMinute = 1f; // 1 real second = 1 game minute by default
    public int homeScore = 0;
    public int awayScore = 0;

    float elapsed;

    void Start() { Refresh(); }

    void Update()
    {
        elapsed += Time.deltaTime;
        Refresh();
    }

    void Refresh()
    {
        int totalGameMinutes = Mathf.FloorToInt(elapsed / Mathf.Max(0.01f, secondsPerGameMinute));
        int mm = Mathf.Clamp(totalGameMinutes, 0, 120);
        if (clockText != null) clockText.text = string.Format("{0:00}:{1:00}", mm, 0);
        if (scoreText != null) scoreText.text = string.Format("{0}  -  {1}", homeScore, awayScore);
    }
}
