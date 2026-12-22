namespace DuskOfEmpire.Sim;

internal sealed class HordeBoard
{
    public bool Started { get; set; }
    public int Waves { get; set; }
    public float Progress { get; set; }
    public float Gap { get; set; }
    public bool PlayerInside { get; set; }

    public void Reset()
    {
        Started = false;
        Waves = 0;
        Progress = 0f;
        Gap = 0f;
        PlayerInside = false;
    }
}
