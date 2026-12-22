namespace DuskOfEmpire.Sim;

internal sealed class NodeCapture
{
    public bool Started { get; set; }
    public bool Captured { get; set; }
    public int Waves { get; set; }
    public float Progress { get; set; }
    public float Gap { get; set; }

    public void Reset()
    {
        Started = false;
        Captured = false;
        Waves = 0;
        Progress = 0f;
        Gap = 0f;
    }
}

internal sealed class HordeBoard
{
    public NodeCapture[] Nodes { get; } = [new(), new(), new()];
    public bool PlayerInside { get; set; }
    public int Active { get; set; }
    public bool Won { get; set; }
    public bool WombPlaced { get; set; }
    public bool StalkerPlaced { get; set; }

    public bool Started => Nodes[0].Started;
    public int Waves
    {
        get
        {
            var n = 0;
            for (var i = 0; i < Nodes.Length; i++)
                n += Nodes[i].Waves;
            return n;
        }
    }

    public float Progress => Nodes[Active].Progress;

    public int CapturedCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < Nodes.Length; i++)
            {
                if (Nodes[i].Captured)
                    n++;
            }

            return n;
        }
    }

    public void Reset()
    {
        for (var i = 0; i < Nodes.Length; i++)
            Nodes[i].Reset();
        PlayerInside = false;
        Active = 0;
        Won = false;
        WombPlaced = false;
        StalkerPlaced = false;
    }
}
