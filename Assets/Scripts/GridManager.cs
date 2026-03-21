using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GridCell
{
    public Vector2Int pos;
    public BlockScript occupier;
    public GameObject cellObject;

    public GridCell(Vector2Int p, GameObject prefab, Transform parent, float cellSize)
    {
        pos = p;
        if (prefab != null)
        {
            cellObject = GameObject.Instantiate(prefab, parent);
            cellObject.transform.localPosition = new Vector3(p.x * cellSize, p.y * cellSize, 0f);
        }
        occupier = null;
    }
}

[System.Serializable]
public class BlockPrefab
{
    public GameObject prefab;
    [Range(0f, 1f)]
    public float spawnChance = 1f; // relative weight
}

public class GridManager : MonoBehaviour
{
    public static GridManager Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (onTick == null) onTick = new UnityEvent();
    }

    [Header("Grid")]
    public int gridWidth = 10;
    public int gridHeight = 20;
    public float cellSize = 1f;

    public GameObject cellPrefab;
    public List<BlockPrefab> blockPrefabs = new List<BlockPrefab>();
    public Transform gridParent;

    public float baseTickRate = 0.5f;

    private float tickRate = 0.5f;
    public UnityEvent onTick;

    public UnityEvent onPlace;

    public GameObject faceParticle;
    public GameObject cheekFaceParticle;
    public GameObject bigFaceParticle;

    public GameObject bigCheekFaceParticle;
    public GameObject deformedFaceParticle;

    public GameObject bigDeformedFaceParticle;
    public GameObject mergeParticle;

    public GameObject rowClearParticle;

    // drop animation settings
    [Header("Drop animation")]
    public float dropLerpDuration = 0.12f;

    // internal
    public GridCell[,] grid;
    private List<BlockScript> activeBlocks = new List<BlockScript>();
    private Dictionary<BlockScript, List<Vector2Int>> occupancyMap = new Dictionary<BlockScript, List<Vector2Int>>();
    private float tickTimer = 0f;

    public bool gameStarted;

    void Start()
    {
        gameStarted = false;
    }

    public void StartGame()
    {
        gameStarted = true;
        InitializeGrid();
        SpawnPiece();
    }

    void Update()
    {
        if (!gameStarted) return;

        if (HasLost())
        {
            gameStarted = false;
            GameManager.Instance.LoseGame();
            return;
        }

        tickTimer += Time.deltaTime;
        if (tickTimer >= tickRate)
        {
            tickTimer = 0f;
            tickRate = baseTickRate - Mathf.Clamp(GameManager.Instance.score / 3000f, 0f, baseTickRate*0.8f);
            GameTick();
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow)) TryMove(Vector2Int.left);
        if (Input.GetKeyDown(KeyCode.RightArrow)) TryMove(Vector2Int.right);
        if (Input.GetKeyDown(KeyCode.DownArrow)) GameTick();
        if (Input.GetKeyDown(KeyCode.Space)) DropDown();
    }

    public void InitializeGrid()
    {
        grid = new GridCell[gridWidth, gridHeight];
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                grid[x, y] = new GridCell(new Vector2Int(x, y), cellPrefab, gridParent, cellSize);
                if (gridHeight - y <= 2)
                {
                    grid[x, y].cellObject.GetComponentInChildren<SpriteRenderer>().color = new Color(1f, 0.33f, 0.33f, 1f);    
                }
            }
        }

        if (gridParent != null)
        {
            gridParent.localPosition = new Vector3(-gridWidth / 2f * cellSize + cellSize / 2f,
                                                   -gridHeight / 2f * cellSize + cellSize / 2f, 0f);
        }
    }

    void SpawnPiece()
    {
        if (blockPrefabs == null || blockPrefabs.Count == 0) return;

        int spawnX = gridWidth / 2;
        int spawnY = gridHeight - 1;

        GameObject prefabToSpawn = ChooseRandomBlock();
        if (prefabToSpawn == null) return;

        GameObject obj = Instantiate(prefabToSpawn, gridParent);
        BlockScript block = obj.GetComponent<BlockScript>();
        if (block == null) return;

        block.isActive = true;
        activeBlocks.Add(block);
        PlaceBlock(block, new Vector2Int(spawnX, spawnY));
    }

    GameObject ChooseRandomBlock()
    {
        float total = 0f;
        foreach (var bp in blockPrefabs)
            total += bp.spawnChance;

        float roll = UnityEngine.Random.value * total;
        float cumulative = 0f;

        foreach (var bp in blockPrefabs)
        {
            cumulative += bp.spawnChance;
            if (roll <= cumulative)
                return bp.prefab;
        }

        return null;
    }

    public Vector3 ToWorldPosition(Vector2Int gridPos)
    {
        return new Vector3(gridPos.x * cellSize, gridPos.y * cellSize, 0f);
    }

    public bool InsideGrid(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < gridWidth && p.y < gridHeight;

    public Vector2Int WorldToGrid(Vector3 pos) => new Vector2Int(Mathf.RoundToInt(pos.x / cellSize), Mathf.RoundToInt(pos.y / cellSize));

    // centralized assignment so occupancy map stays accurate
    void SetOccupierAt(Vector2Int pos, BlockScript b)
    {
        if (!InsideGrid(pos)) return;

        var previous = grid[pos.x, pos.y].occupier;
        if (previous == b) return;

        if (previous != null)
        {
            if (occupancyMap.TryGetValue(previous, out var prevList))
            {
                prevList.Remove(pos);
                if (prevList.Count == 0) occupancyMap.Remove(previous);
            }
        }

        grid[pos.x, pos.y].occupier = b;

        if (b != null)
        {
            if (!occupancyMap.TryGetValue(b, out var list))
            {
                list = new List<Vector2Int>();
                occupancyMap[b] = list;
            }
            if (!list.Contains(pos)) list.Add(pos);
        }
    }

    void ClearOccupierAt(Vector2Int pos)
    {
        SetOccupierAt(pos, null);
    }

    void PlaceBlock(BlockScript block, Vector2Int pos)
    {
        if (!InsideGrid(pos)) return;

        // remove previous references for this block
        RemoveBlockFromMap(block);

        SetOccupierAt(pos, block);

        // set visual instantly for placement and any non-drop moves
        var positions = GetPositionsForBlock(block);
        float sx = 0f, sy = 0f;
        foreach (var np in positions) { sx += np.x; sy += np.y; }
        float cx = sx / positions.Count;
        float cy = sy / positions.Count;
        block.transform.localPosition = new Vector3(cx * cellSize, cy * cellSize, 0f);
    }

    void RemoveBlockFromMap(BlockScript b)
    {
        if (b == null) return;
        if (!occupancyMap.TryGetValue(b, out var list)) return;
        foreach (var p in new List<Vector2Int>(list))
        {
            if (InsideGrid(p) && grid[p.x, p.y].occupier == b)
                grid[p.x, p.y].occupier = null;
        }
        occupancyMap.Remove(b);
    }

    public List<Vector2Int> GetPositionsForBlock(BlockScript b)
    {
        if (b == null) return new List<Vector2Int>();
        if (occupancyMap.TryGetValue(b, out var list)) return new List<Vector2Int>(list);
        return new List<Vector2Int>();
    }

    void UpdateActiveBlocks()
    {
        activeBlocks.RemoveAll(b => b == null || !b.isActive);
    }

    void GameTick()
    {
        UpdateActiveBlocks();
        // before: onTick?.Invoke();
        Debug.Log("GridManager.GameTick - invoking onTick");
        onTick?.Invoke();

        var snapshot = activeBlocks.ToArray();
        var toPlace = new List<BlockScript>();

        foreach (var block in snapshot)
        {
            if (block == null) continue;
            var positions = GetPositionsForBlock(block);

            // If no recorded positions, compute from transform
            if (positions.Count == 0)
            {
                var p = WorldToGrid(block.transform.localPosition);
                positions.Add(p);
                SetOccupierAt(p, block);
            }

            // Check if block can move down by one
            bool blocked = false;
            foreach (var p in positions)
            {
                var below = new Vector2Int(p.x, p.y - 1);
                if (!InsideGrid(below))
                {
                    blocked = true; break;
                }
                var occ = grid[below.x, below.y].occupier;
                if (occ != null && occ != block)
                {
                    blocked = true; break;
                }
            }

            if (blocked)
            {
                toPlace.Add(block);
                continue;
            }

            // move block down by one (instant for active falling piece)
            foreach (var p in positions) ClearOccupierAt(p);
            var newPositions = new List<Vector2Int>();
            foreach (var p in positions)
            {
                var np = new Vector2Int(p.x, p.y - 1);
                SetOccupierAt(np, block);
                newPositions.Add(np);
            }

            // update transform to center of occupied cells immediately
            float sx = 0f, sy = 0f;
            foreach (var np in newPositions) { sx += np.x; sy += np.y; }
            float cx = sx / newPositions.Count;
            float cy = sy / newPositions.Count;
            block.transform.localPosition = new Vector3(cx * cellSize, cy * cellSize, 0f);
        }

        bool blockPlaced = false;
        foreach (var b in toPlace) if (b != null)
        {
            b.isActive = false;
            b.OnPlaced(this);
            blockPlaced = true;
        }
        activeBlocks.RemoveAll(b => b == null || !b.isActive);

        if (blockPlaced)
        {
            onPlace.Invoke();
        }
        MergeSquares();
        CheckForFaces();
        CheckForFullRows();

        // run drop animation and then merges/spawn after it finishes
        StartCoroutine(DropThenMergeRoutine());
    }

    void TryMove(Vector2Int dir)
    {
        var snapshot = activeBlocks.ToArray();
        if (snapshot.Length == 0) return;

        // validate move for all active blocks
        foreach (var block in snapshot)
        {
            var positions = GetPositionsForBlock(block);
            if (positions.Count == 0)
            {
                positions.Add(WorldToGrid(block.transform.localPosition));
            }

            foreach (var p in positions)
            {
                var np = p + dir;
                if (!InsideGrid(np)) return;
                var occ = grid[np.x, np.y].occupier;
                if (occ != null && occ != block) return;
            }
        }

        // apply move
        foreach (var block in snapshot)
        {
            var positions = GetPositionsForBlock(block);
            foreach (var p in positions) ClearOccupierAt(p);
            var newPositions = new List<Vector2Int>();
            foreach (var p in positions)
            {
                var np = p + dir;
                SetOccupierAt(np, block);
                newPositions.Add(np);
            }

            float sx = 0f, sy = 0f;
            foreach (var np in newPositions) { sx += np.x; sy += np.y; }
            float cx = sx / newPositions.Count;
            float cy = sy / newPositions.Count;
            block.transform.localPosition = new Vector3(cx * cellSize, cy * cellSize, 0f);
        }
    }

    void DropDown()
    {
        if (activeBlocks.Count == 0) return;

        var snapshot = activeBlocks.ToArray();
        var toPlace = new List<BlockScript>();

        foreach (var block in snapshot)
        {
            var positions = GetPositionsForBlock(block);
            if (positions.Count == 0)
            {
                positions.Add(WorldToGrid(block.transform.localPosition));
                SetOccupierAt(positions[0], block);
            }

            // compute maximum drop steps before collision
            int maxDrop = int.MaxValue;
            foreach (var p in positions)
            {
                int drop = 0;
                for (int y = p.y - 1; y >= 0; y--)
                {
                    var occ = grid[p.x, y].occupier;
                    if (occ == null || occ == block) drop++; else break;
                }
                if (drop < maxDrop) maxDrop = drop;
            }

            if (maxDrop <= 0)
            {
                toPlace.Add(block);
                continue;
            }

            // move block down by maxDrop instantly for DropDown
            foreach (var p in positions) ClearOccupierAt(p);
            var newPositions = new List<Vector2Int>();
            foreach (var p in positions)
            {
                var np = new Vector2Int(p.x, p.y - maxDrop);
                SetOccupierAt(np, block);
                newPositions.Add(np);
            }

            float sx = 0f, sy = 0f;
            foreach (var np in newPositions) { sx += np.x; sy += np.y; }
            float cx = sx / newPositions.Count;
            float cy = sy / newPositions.Count;
            block.transform.localPosition = new Vector3(cx * cellSize, cy * cellSize, 0f);

            toPlace.Add(block);
        }

        foreach (var b in toPlace) if (b != null)
        {
            b.isActive = false;
            b.OnPlaced(this);
        }
        activeBlocks.RemoveAll(b => b == null || !b.isActive);

        onPlace.Invoke();

        if (activeBlocks.Count == 0) SpawnPiece();

        MergeSquares();
        CheckForFaces();
    }

    public bool HasLost()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            var occ1 = grid[x, gridHeight - 1].occupier;
            if (occ1 != null && !occ1.isActive) return true;
            var occ2 = grid[x, gridHeight - 2].occupier;
            if (occ2 != null && !occ2.isActive) return true;
        }
        return false;
    }

    // Centralized unified removal function
    // Removes the occupier at pos. If destroyWholeBlock is true the whole block object is removed
    private void RemoveCellInternal(Vector2Int pos, bool destroyWholeBlock = true)
    {
        if (!InsideGrid(pos)) return;
        var b = grid[pos.x, pos.y].occupier;
        if (b == null) return;

        if (destroyWholeBlock)
        {
            // clear every cell this block occupies (uses SetOccupierAt so occupancyMap stays correct)
            if (occupancyMap.TryGetValue(b, out var positions))
            {
                var copy = new List<Vector2Int>(positions);
                foreach (var p in copy)
                {
                    if (InsideGrid(p) && grid[p.x, p.y].occupier == b)
                        SetOccupierAt(p, null);
                }
            }
            else
            {
                // fallback: clear the single cell
                SetOccupierAt(pos, null);
            }

            // finalize removal: remove from active list and start destruction fade
            if (b != null)
            {
                activeBlocks.Remove(b);
                b.PlayDestruction(this);
            }

            return;
        }

        // remove only this cell
        SetOccupierAt(pos, null);

        // if block has no remaining positions, trigger destruction fade
        if (!occupancyMap.ContainsKey(b))
        {
            if (b != null)
            {
                activeBlocks.Remove(b);
                b.PlayDestruction(this);
            }
        }
    }

    // Public removal helpers (thin wrappers)
    public void RemoveCellAt(Vector2Int pos, bool destroyWholeBlock = true)
    {
        RemoveCellInternal(pos, destroyWholeBlock);
    }

    public void RemoveColumn(int x, bool destroyObjects = true)
    {
        if (x < 0 || x >= gridWidth) return;
        for (int y = 0; y < gridHeight; y++)
            RemoveCellInternal(new Vector2Int(x, y), destroyObjects);
    }

    public void RemoveRow(int y, bool destroyObjects = true)
    {
        if (y < 0 || y >= gridHeight) return;
        for (int x = 0; x < gridWidth; x++)
            RemoveCellInternal(new Vector2Int(x, y), destroyObjects);
    }

    public void RemoveBlocks(IEnumerable<Vector2Int> positions)
    {
        foreach (var pos in positions) RemoveCellInternal(pos, true);
    }

    public void RemoveBlock(BlockScript b)
    {
        if (b == null) return;

        if (occupancyMap.TryGetValue(b, out var list) && list.Count > 0)
        {
            RemoveCellInternal(list[0], true);
            return;
        }

        activeBlocks.Remove(b);
        b.PlayDestruction(this);
    }

    void CheckForFullRows()
    {
        Debug.Log("Checking for full rows");
        bool clearedAny = false;

        for (int y = 0; y < gridHeight; y++)
        {
            // use first non-border cell as reference
            var firstOccupier = grid[0, y].occupier;
            if (firstOccupier == null)
                continue;

            BlockType rowBlockType = firstOccupier.type;
            bool allSame = true;

            for (int x = 0; x < gridWidth; x++)
            {
                var occ = grid[x, y].occupier;
                if (occ == null || occ.type != rowBlockType)
                {
                    allSame = false;
                    break;
                }
            }

            if (allSame)
            {
                int centerX = gridWidth / 2;
                var centerOcc = grid[centerX, y].occupier;
                Vector3 pos = centerOcc != null
                    ? centerOcc.gameObject.transform.position
                    : new Vector3(centerX, y, 0f);

                Instantiate(rowClearParticle, pos, Quaternion.identity);
                GameManager.Instance.AddScore(50);
                RemoveRow(y);

                clearedAny = true;

                y--;
            }
        }

        if (clearedAny)
            StartCoroutine(DropThenMergeRoutine());
    }


    void CheckForFaces()
    {
        // small faces
        for (int x = 1; x < gridWidth - 1; x++)
        {
            for (int y = 1; y < gridHeight; y++)
            {
                if (CheckForSmallFaceWithCheeks(x, y)) return;
                if (CheckForSmallFace(x, y)) return;
            }
        }

        // big faces
        for (int x = 0; x <= gridWidth - 6; x++)
        {
            for (int y = 2; y <= gridHeight - 3; y++)
            {
                if (CheckForBigFaceWithCheeks(x, y)) return;
                if (CheckForBigFace(x, y)) return;
            }
        }
    }

    bool CheckForSmallFace(int x, int y)
    {
        if (!InsideGrid(new Vector2Int(x - 1, y))) return false;
        if (!InsideGrid(new Vector2Int(x + 1, y))) return false;
        if (!InsideGrid(new Vector2Int(x, y))) return false;
        if (!InsideGrid(new Vector2Int(x, y - 1))) return false;

        BlockScript left = grid[x - 1, y].occupier;
        BlockScript right = grid[x + 1, y].occupier;
        BlockScript nose = grid[x, y].occupier;
        BlockScript mouth = grid[x, y - 1].occupier;

        if (left == null || right == null || nose == null || mouth == null) return false;

        if (left.type == BlockType.Eye && right.type == BlockType.Eye && nose.type == BlockType.Nose && mouth.type == BlockType.Mouth)
        {
            var positions = new List<Vector2Int>
            {
                new Vector2Int(x - 1, y),
                new Vector2Int(x + 1, y),
                new Vector2Int(x, y),
                new Vector2Int(x, y - 1)
            };

            var blocks = new List<BlockScript> { left, right, nose, mouth };
            int firstMerge = blocks[0].mergeCount;
            foreach (var b in blocks)
            {
                if (b.mergeCount != firstMerge)
                {
                    GameManager.Instance.AddScore(-10);
                    var sample = nose != null ? nose : blocks.Find(b2 => b2 != null);
                    if (deformedFaceParticle != null && sample != null)
                        Instantiate(deformedFaceParticle, sample.transform.position, Quaternion.identity);

                    RemoveBlocks(positions);
                    StartCoroutine(DropThenMergeRoutine());
                    return true;
                }
            }

            GameManager.Instance.AddScore(20);
            if (faceParticle != null) Instantiate(faceParticle, nose.transform.position, Quaternion.identity);

            RemoveBlocks(positions);
            StartCoroutine(DropThenMergeRoutine());
            return true;
        }

        return false;
    }

    bool CheckForSmallFaceWithCheeks(int x, int y)
    {
        if (!InsideGrid(new Vector2Int(x - 1, y))) return false;
        if (!InsideGrid(new Vector2Int(x + 1, y))) return false;
        if (!InsideGrid(new Vector2Int(x, y))) return false;
        if (!InsideGrid(new Vector2Int(x, y - 1))) return false;
        if (!InsideGrid(new Vector2Int(x - 1, y - 1))) return false;
        if (!InsideGrid(new Vector2Int(x + 1, y - 1))) return false;

        BlockScript left = grid[x - 1, y].occupier;
        BlockScript right = grid[x + 1, y].occupier;
        BlockScript nose = grid[x, y].occupier;
        BlockScript mouth = grid[x, y - 1].occupier;
        BlockScript leftCheek = grid[x - 1, y - 1].occupier;
        BlockScript rightCheek = grid[x + 1, y - 1].occupier;

        if (left == null || right == null || nose == null || mouth == null) return false;
        if (!(left.type == BlockType.Eye && right.type == BlockType.Eye && nose.type == BlockType.Nose && mouth.type == BlockType.Mouth)) return false;
        if (leftCheek == null || rightCheek == null) return false;
        if (!(leftCheek.type == BlockType.Skin && rightCheek.type == BlockType.Skin)) return false;

        var positions = new List<Vector2Int>
        {
            new Vector2Int(x - 1, y),
            new Vector2Int(x + 1, y),
            new Vector2Int(x, y),
            new Vector2Int(x, y - 1),
            new Vector2Int(x - 1, y - 1),
            new Vector2Int(x + 1, y - 1)
        };

        var blocks = new List<BlockScript> { left, right, nose, mouth, leftCheek, rightCheek };
        int firstMerge = blocks[0].mergeCount;
        foreach (var b in blocks)
        {
            if (b.mergeCount != firstMerge)
            {
                GameManager.Instance.AddScore(-10);
                var sample = nose != null ? nose : blocks.Find(b2 => b2 != null);
                if (deformedFaceParticle != null && sample != null)
                    Instantiate(deformedFaceParticle, sample.transform.position, Quaternion.identity);

                RemoveBlocks(positions);
                StartCoroutine(DropThenMergeRoutine());
                return true;
            }
        }

        GameManager.Instance.AddScore(50);
        if (cheekFaceParticle != null) Instantiate(cheekFaceParticle, nose.transform.position, Quaternion.identity);

        RemoveBlocks(positions);
        StartCoroutine(DropThenMergeRoutine());
        return true;
    }

    bool CheckForBigFace(int x, int y)
    {
        if (!InsideGrid(new Vector2Int(x, y))) return false;
        if (!InsideGrid(new Vector2Int(x + 5, y + 1))) return false;
        if (!InsideGrid(new Vector2Int(x + 2, y - 2))) return false;

        bool leftEyes = HasType(x, y, BlockType.Eye) && HasType(x + 1, y, BlockType.Eye) && HasType(x, y + 1, BlockType.Eye) && HasType(x + 1, y + 1, BlockType.Eye);
        bool rightEyes = HasType(x + 4, y, BlockType.Eye) && HasType(x + 5, y, BlockType.Eye) && HasType(x + 4, y + 1, BlockType.Eye) && HasType(x + 5, y + 1, BlockType.Eye);
        bool noses = HasType(x + 2, y, BlockType.Nose) && HasType(x + 3, y, BlockType.Nose) && HasType(x + 2, y + 1, BlockType.Nose) && HasType(x + 3, y + 1, BlockType.Nose);
        bool mouths = HasType(x + 2, y - 2, BlockType.Mouth) && HasType(x + 3, y - 2, BlockType.Mouth) && HasType(x + 2, y - 1, BlockType.Mouth) && HasType(x + 3, y - 1, BlockType.Mouth);

        if (!(leftEyes && rightEyes && noses && mouths)) return false;

        var blocksToRemove = new Vector2Int[]
        {
            new Vector2Int(x, y), new Vector2Int(x + 1, y), new Vector2Int(x, y + 1), new Vector2Int(x + 1, y + 1),
            new Vector2Int(x + 4, y), new Vector2Int(x + 5, y), new Vector2Int(x + 4, y + 1), new Vector2Int(x + 5, y + 1),
            new Vector2Int(x + 2, y), new Vector2Int(x + 3, y), new Vector2Int(x + 2, y + 1), new Vector2Int(x + 3, y + 1),
            new Vector2Int(x + 2, y - 2), new Vector2Int(x + 3, y - 2), new Vector2Int(x + 2, y - 1), new Vector2Int(x + 3, y - 1)
        };

        var blocks = new List<BlockScript>();
        foreach (var p in blocksToRemove)
        {
            var b = grid[p.x, p.y].occupier;
            if (b == null) return false;
            blocks.Add(b);
        }

        int firstMerge = blocks[0].mergeCount;
        foreach (var b in blocks)
        {
            if (b.mergeCount != firstMerge)
            {
                GameManager.Instance.AddScore(-10);
                var sample = grid[x + 2, y].occupier;
                if (bigDeformedFaceParticle != null && sample != null)
                    Instantiate(bigDeformedFaceParticle, sample.transform.position + new Vector3(0.5f, 0.3f, 0f), Quaternion.identity);

                RemoveBlocks(blocksToRemove);
                StartCoroutine(DropThenMergeRoutine());
                return true;
            }
        }

        GameManager.Instance.AddScore(100);

        var sampleGood = grid[x + 2, y].occupier;
        if (bigFaceParticle != null && sampleGood != null)
            Instantiate(bigFaceParticle, sampleGood.transform.position + new Vector3(0.5f, 0.3f, 0f), Quaternion.identity);

        RemoveBlocks(blocksToRemove);
        StartCoroutine(DropThenMergeRoutine());
        return true;
    }

    bool CheckForBigFaceWithCheeks(int x, int y)
    {
        if (!InsideGrid(new Vector2Int(x, y))) return false;
        if (!InsideGrid(new Vector2Int(x + 5, y + 1))) return false;
        if (!InsideGrid(new Vector2Int(x + 2, y - 2))) return false;

        bool leftEyes = HasType(x, y, BlockType.Eye) && HasType(x + 1, y, BlockType.Eye) && HasType(x, y + 1, BlockType.Eye) && HasType(x + 1, y + 1, BlockType.Eye);
        bool rightEyes = HasType(x + 4, y, BlockType.Eye) && HasType(x + 5, y, BlockType.Eye) && HasType(x + 4, y + 1, BlockType.Eye) && HasType(x + 5, y + 1, BlockType.Eye);
        bool noses = HasType(x + 2, y, BlockType.Nose) && HasType(x + 3, y, BlockType.Nose) && HasType(x + 2, y + 1, BlockType.Nose) && HasType(x + 3, y + 1, BlockType.Nose);
        bool mouths = HasType(x + 2, y - 2, BlockType.Mouth) && HasType(x + 3, y - 2, BlockType.Mouth) && HasType(x + 2, y - 1, BlockType.Mouth) && HasType(x + 3, y - 1, BlockType.Mouth);
        bool leftCheeks = HasType(x, y - 2, BlockType.Skin) && HasType(x + 1, y - 2, BlockType.Skin) && HasType(x , y - 1, BlockType.Skin) && HasType(x + 1, y - 1, BlockType.Skin);
        bool rightCheeks = HasType(x+4, y - 2, BlockType.Skin) && HasType(x +4, y - 2, BlockType.Skin) && HasType(x+5 , y - 1, BlockType.Skin) && HasType(x +5, y - 1, BlockType.Skin);

        if (!(leftEyes && rightEyes && noses && mouths && leftCheeks && rightCheeks)) return false;

        var blocksToRemove = new List<Vector2Int>
        {
            new Vector2Int(x, y), new Vector2Int(x + 1, y), new Vector2Int(x, y + 1), new Vector2Int(x + 1, y + 1),
            new Vector2Int(x + 4, y), new Vector2Int(x + 5, y), new Vector2Int(x + 4, y + 1), new Vector2Int(x + 5, y + 1),
            new Vector2Int(x + 2, y), new Vector2Int(x + 3, y), new Vector2Int(x + 2, y + 1), new Vector2Int(x + 3, y + 1),
            new Vector2Int(x + 2, y - 2), new Vector2Int(x + 3, y - 2), new Vector2Int(x + 2, y - 1), new Vector2Int(x + 3, y - 1),
            new Vector2Int(x, y - 2), new Vector2Int(x + 1, y - 2), new Vector2Int(x , y - 1), new Vector2Int(x + 1, y - 1),
            new Vector2Int(x+4, y - 2), new Vector2Int(x +4, y - 2), new Vector2Int(x+5 , y - 1), new Vector2Int(x +5, y - 1)
        };

        var blocks = new List<BlockScript>();
        foreach (var p in blocksToRemove)
        {
            var b = grid[p.x, p.y].occupier;
            if (b == null) return false;
            blocks.Add(b);
        }

        int firstMerge = blocks[0].mergeCount;
        foreach (var b in blocks)
        {
            if (b.mergeCount != firstMerge)
            {
                GameManager.Instance.AddScore(-10);
                var sample = grid[x + 2, y].occupier;
                if (bigDeformedFaceParticle != null && sample != null)
                    Instantiate(bigDeformedFaceParticle, sample.transform.position + new Vector3(0.5f, 0.3f, 0f), Quaternion.identity);

                RemoveBlocks(blocksToRemove);
                StartCoroutine(DropThenMergeRoutine());
                return true;
            }
        }

        GameManager.Instance.AddScore(150);

        var sampleGood = grid[x + 2, y].occupier;
        if (bigCheekFaceParticle != null && sampleGood != null)
            Instantiate(bigCheekFaceParticle, sampleGood.transform.position + new Vector3(0.5f, 0.3f, 0f), Quaternion.identity);

        RemoveBlocks(blocksToRemove);
        StartCoroutine(DropThenMergeRoutine());
        return true;
    }



    // Coroutine-based drop path. Animates each block that moves down one step.
    IEnumerator DropBlocksCoroutine()
    {
        bool movedAny;
        int safety = 0;

        do
        {
            movedAny = false;
            safety++;
            if (safety > gridHeight + 5) break;

            var seen = new List<BlockScript>();
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    var b = grid[x, y].occupier;
                    if (b == null) continue;
                    if (b.isActive) continue;
                    if (seen.Contains(b)) continue;
                    seen.Add(b);
                }
            }

            // list of animation tasks to run this pass
            int runningAnimations = 0;
            List<IEnumerator> animCoroutines = new List<IEnumerator>();

            foreach (var b in seen)
            {
                var positions = GetPositionsForBlock(b);
                if (positions.Count == 0) continue;

                bool canMoveDown = true;
                foreach (var p in positions)
                {
                    var below = new Vector2Int(p.x, p.y - 1);
                    if (!InsideGrid(below)) { canMoveDown = false; break; }
                    var occ = grid[below.x, below.y].occupier;
                    if (occ != null && occ != b) { canMoveDown = false; break; }
                }

                if (!canMoveDown) continue;

                // update occupancy instantly for game logic
                foreach (var p in positions) ClearOccupierAt(p);
                var newPositions = new List<Vector2Int>();
                foreach (var p in positions)
                {
                    var np = new Vector2Int(p.x, p.y - 1);
                    SetOccupierAt(np, b);
                    newPositions.Add(np);
                }

                // compute target world position
                float sx = 0f, sy = 0f;
                foreach (var np in newPositions) { sx += np.x; sy += np.y; }
                float cx = sx / newPositions.Count;
                float cy = sy / newPositions.Count;
                Vector3 targetWorld = new Vector3(cx * cellSize, cy * cellSize, 0f);

                // start animation coroutine for this block
                runningAnimations++;
                animCoroutines.Add(AnimateBlockTo(b, targetWorld, dropLerpDuration, () => runningAnimations--));

                movedAny = true;
            }

            // run all animations in parallel and wait for completion
            foreach (var c in animCoroutines) StartCoroutine(c);
            yield return new WaitUntil(() => runningAnimations == 0);

        } while (movedAny);

        yield break;
    }

    // wrapper that runs drop coroutine then merges and spawns if needed
    IEnumerator DropThenMergeRoutine()
    {
        yield return StartCoroutine(DropBlocksCoroutine());

        MergeSquares();

        // after merges, another round of drops may be necessary; run recursively until stable
        // call DropBlocks again if merge created empty space
        yield return StartCoroutine(DropBlocksCoroutine());

        // after final settles, possibly spawn piece
        if (activeBlocks.Count == 0) SpawnPiece();
    }

    // helper that animates a single block's localPosition to target over duration.
    IEnumerator AnimateBlockTo(BlockScript block, Vector3 targetLocal, float duration, Action onComplete)
    {
        if (block == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        float elapsed = 0f;
        Vector3 start = block.transform.localPosition;

        // if duration is very small do instant set
        if (duration <= 0.0001f)
        {
            block.transform.localPosition = targetLocal;
            onComplete?.Invoke();
            yield break;
        }

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            block.transform.localPosition = Vector3.Lerp(start, targetLocal, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        block.transform.localPosition = targetLocal;
        onComplete?.Invoke();
    }

    void MergeSquares()
    {
        for (int x = 0; x < gridWidth - 1; x++)
        {
            for (int y = 0; y < gridHeight - 1; y++)
            {
                BlockScript b00 = grid[x, y].occupier;
                BlockScript b10 = grid[x + 1, y].occupier;
                BlockScript b01 = grid[x, y + 1].occupier;
                BlockScript b11 = grid[x + 1, y + 1].occupier;

                if (b00 == null || b10 == null || b01 == null || b11 == null) continue;
                if (b00.type != b10.type || b00.type != b01.type || b00.type != b11.type) continue;
                if (b00.mergeCount != 0 || b10.mergeCount != 0 || b01.mergeCount != 0 || b11.mergeCount != 0) continue;

                BlockType type = b00.type;
                Sprite sprite = b00.spriteRenderer.sprite;

                RemoveBlocks(new List<Vector2Int> { new Vector2Int(x, y), new Vector2Int(x + 1, y), new Vector2Int(x, y + 1), new Vector2Int(x + 1, y + 1) });

                GameObject newBlock = Instantiate(blockPrefabs[0].prefab, gridParent);
                BlockScript merged = newBlock.GetComponent<BlockScript>();
                merged.type = type;
                if (merged.spriteRenderer == null) merged.spriteRenderer = merged.gameObject.GetComponent<SpriteRenderer>();
                merged.spriteRenderer.sprite = sprite;
                merged.isActive = false;
                merged.mergeCount = 1;

                newBlock.transform.localPosition = new Vector3(x * cellSize + cellSize * 0.5f, y * cellSize + cellSize * 0.5f, 0f);
                newBlock.transform.localScale *= 2f;

                GameManager.Instance.AddScore(5);

                if (mergeParticle != null) Instantiate(mergeParticle, newBlock.transform.position, Quaternion.identity);

                SetOccupierAt(new Vector2Int(x, y), merged);
                SetOccupierAt(new Vector2Int(x + 1, y), merged);
                SetOccupierAt(new Vector2Int(x, y + 1), merged);
                SetOccupierAt(new Vector2Int(x + 1, y + 1), merged);
            }
        }
    }

    bool HasType(int x, int y, BlockType type)
    {
        if (!InsideGrid(new Vector2Int(x, y))) return false;
        var occ = grid[x, y].occupier;
        return occ != null && occ.type == type;
    }
}
