using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;

// Attach this to a block prefab and add it to the BlockScript.behaviours array.
// It uses GridManager.onTick to test a small chance per tick.
// On explosion it destroys every block in the chosen column.
public class NOSEBLOCK : MonoBehaviour, IBlockBehavior
{

    private GridManager gm;
    private BlockScript host;
    private UnityAction tickAction;
    public GameObject noseBleedEffect;

    private int ticksPlaced;

    public int lifeTime = 200;

    public void OnPlaced(GridManager gm, BlockScript host)
    {
        this.gm = gm;
        this.host = host;
        tickAction = Tick;
        lifeTime += Random.Range(-50, 50);
        if (gm != null)
            gm.onTick.AddListener(tickAction);
    }

    public void OnRemoved(GridManager gm, BlockScript host)
    {
        if (gm != null && tickAction != null)
            gm.onTick.RemoveListener(tickAction);
        this.gm = null;
        this.host = null;
        tickAction = null;
    }

    void Tick()
    {
        Debug.Log("TICK");
        gm = GridManager.Instance;
        if (gm == null || host == null) return;

        ticksPlaced += 1;

        if (ticksPlaced > lifeTime)
        {
            // optional visual
            if (noseBleedEffect != null)
            {
                // position effect at middle of column top
                var worldPos = transform.position;
                Instantiate(noseBleedEffect, worldPos, Quaternion.identity);
            }
            ticksPlaced = 0;
            Invoke("CallForBlockDestruction", 3f);
        }
    }

    public void CallForBlockDestruction()
    {
        var gm = GridManager.Instance;
        if (gm == null || host == null) return;

        var positions = gm.GetPositionsForBlock(host);
        if (positions == null || positions.Count == 0) return;

        // pick the first occupied column of the host
        int col = positions[0].x;

        // find the lowest occupied y among the host's cells
        int minY = int.MaxValue;
        foreach (var p in positions)
        {
        if (p.y < minY) minY = p.y;
        }

        // if the host sits at the bottom row nothing lies under it
        if (minY <= 0) return;

        var targets = new List<Vector2Int>();

        // gather all cells in the same column below the host
        for (int y = 0; y < minY; y++)
        {
        targets.Add(new Vector2Int(col, y));
        }

        if (targets.Count == 0) return;

        gm.RemoveBlocks(targets);
    }

    void OnDestroy()
    {
        // ensure unsubscribed
        if (gm != null && tickAction != null)
            gm.onTick.RemoveListener(tickAction);
    }
}
