using UnityEngine;
using UnityEngine.Events;

// Attach this to a block prefab and add it to the BlockScript.behaviours array.
// It uses GridManager.onTick to test a small chance per tick.
// On explosion it destroys every block in the chosen column.
public class PimpleBlock : MonoBehaviour, IBlockBehavior
{
    [Range(0f, 1f)]
    public float chancePerTick = 0.02f; // 2% per tick by default

    private GridManager gm;
    private BlockScript host;
    private UnityAction tickAction;
    public GameObject explosionEffect;

    public void OnPlaced(GridManager gm, BlockScript host)
    {
        Debug.Log("PIMPLESCRIPT ACTIVE ");
        this.gm = gm;
        this.host = host;
        tickAction = Tick;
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

        if (Random.value >= chancePerTick) return;

        // pick a column from host's occupied cells (use first if multi-cell)
        var positions = gm.GetPositionsForBlock(host);
        if (positions == null || positions.Count == 0) return;
        int col = positions[0].x;

        // optional visual
        if (explosionEffect != null)
        {
            // position effect at middle of column top
            var worldPos = transform.position;
            Instantiate(explosionEffect, worldPos, Quaternion.identity);
        }

        gm.RemoveColumn(col);
        
    }

    void OnDestroy()
    {
        // ensure unsubscribed
        if (gm != null && tickAction != null)
            gm.onTick.RemoveListener(tickAction);
    }
}
