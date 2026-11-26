using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Ready, Playing, Won, Lost }

/// <summary>
/// Singleton que controla el flujo de la misión: Ready -> Playing -> Won / Lost.
/// </summary>
public class GameManager : Singleton<GameManager>
{
    public GameState State { get; private set; } = GameState.Ready;

    /// <summary>True cuando el avión cruzó la línea de salida (se activan las amenazas).</summary>
    public bool MissionStarted { get; private set; }

    public float MissionTime { get; private set; }
    public string ResultMessage { get; private set; } = "";

    public event Action<GameState> OnStateChanged;
    public event Action OnMissionStarted;

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;
        Time.timeScale = 1f;
    }

    void Update()
    {
        switch (State)
        {
            case GameState.Ready:
                if (GameInput.ConfirmPressed) BeginFlight();
                break;
            case GameState.Playing:
                MissionTime += Time.deltaTime;
                break;
            case GameState.Won:
            case GameState.Lost:
                if (GameInput.RestartPressed) Restart();
                break;
        }
    }

    public void BeginFlight()
    {
        if (State != GameState.Ready) return;
        MissionTime = 0f;
        PlaneController.Instance.Launch();
        SetState(GameState.Playing);
    }

    /// <summary>Llamado por WaypointManager al cruzar la línea de salida del Punto A.</summary>
    public void StartMission()
    {
        if (MissionStarted) return;
        MissionStarted = true;
        OnMissionStarted?.Invoke();
    }

    public void Win()
    {
        if (State != GameState.Playing) return;
        ResultMessage = "Pasajero salvado";
        AudioManager.Instance.PlayWin();
        SetState(GameState.Won);
    }

    public void Lose(string reason)
    {
        if (State != GameState.Playing) return;
        ResultMessage = reason;
        SetState(GameState.Lost);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void SetState(GameState s)
    {
        State = s;
        OnStateChanged?.Invoke(s);
    }
}
