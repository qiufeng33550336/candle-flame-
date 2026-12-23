using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// 敌人寻路用的运行时 NavMesh。
/// 不依赖场景里预先烘焙好的导航数据：第一次需要时收集场景里的碰撞体，
/// 在敌人和玩家附近动态烘焙一块 NavMesh，然后用 NavMesh.CalculatePath 求路径。
/// 玩家跑出这块范围时会自动以新的位置重新烘焙。
/// 多个敌人共用同一块 NavMesh，只会烘焙一次。
/// 只修改 Assets/Scripts/Enemy 下的文件，场景 / 预制体不需要任何改动。
/// </summary>
public static class Enemy_Navigation
{
    /// <summary>寻路代理参数（一般取敌人 CharacterController 的尺寸再留一点余量）。</summary>
    public struct AgentParams
    {
        public float radius;     // 代理半径：路径会和墙保持这个距离
        public float height;     // 代理高度：低于这个高度的缝隙 / 洞不连通
        public float climb;      // 能跨上的台阶高度
        public float slope;      // 能走的坡度上限（度）
        public float voxelSize;  // 体素大小：越小越精细，烘焙越慢
    }

    // 烘焙范围：以敌人和玩家的中点为圆心，只烘焙附近区域，避免整张大场景烘焙太慢。
    private const float RegionPadding = 800f;
    private const float MinRegionHalfExtent = 1200f;
    private const float MaxRegionHalfExtent = 3200f;
    private const float VerticalPaddingBelow = 60f;
    private const float VerticalPaddingAbove = 120f;
    private const float BoundsEdgeMargin = 16f;
    private const float FailedBuildRetryDelay = 1f;
    private const int AgentTypeID = 0;
    private const int TileSize = 128;

    private static NavMeshData navMeshData;
    private static NavMeshDataInstance navMeshInstance;
    private static Bounds bakedBounds;
    private static NavMeshQueryFilter pathFilter;
    private static AgentParams builtParams;
    private static int builtSceneHandle = -1;
    private static bool built;
    private static bool buildFailed;
    private static float lastBuildAttemptTime = -999f;
    private static bool warnedNoSources;
    private static int version;

    /// <summary>每次重新烘焙都会加 1，调用方用它判断旧路径是否已经过期。</summary>
    public static int Version => version;

    /// <summary>当前场景里是否已经有一块可用的运行时 NavMesh。</summary>
    public static bool IsReady
    {
        get
        {
            if (!built || navMeshData == null) return false;
            if (builtSceneHandle != SceneManager.GetActiveScene().handle)
            {
                ReleaseInstance();
                builtSceneHandle = -1;
                built = false;
                return false;
            }
            return true;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ReleaseInstance();
        builtSceneHandle = -1;
        built = false;
        buildFailed = false;
        lastBuildAttemptTime = -999f;
        warnedNoSources = false;
        version++;
    }

    private static void ReleaseInstance()
    {
        if (navMeshInstance.valid)
            NavMesh.RemoveNavMeshData(navMeshInstance);
        navMeshInstance = default(NavMeshDataInstance);

        if (navMeshData != null)
        {
            if (Application.isPlaying)
                Object.Destroy(navMeshData);
            else
                Object.DestroyImmediate(navMeshData);
        }
        navMeshData = null;
        built = false;
    }

    /// <summary>
    /// 确保 from / to（敌人和玩家）附近有一块可用的 NavMesh，返回是否可用。
    /// 已经烘焙过且覆盖这两个点就直接复用；否则在当前场景重新烘焙。
    /// </summary>
    public static bool EnsureReady(Vector3 from, Vector3 to, AgentParams p)
    {
        int sceneHandle = SceneManager.GetActiveScene().handle;
        if (builtSceneHandle != sceneHandle)
        {
            ReleaseInstance();
            builtSceneHandle = sceneHandle;
            built = false;
            buildFailed = false;
            warnedNoSources = false;
        }

        // 已经烘焙好、参数一致、两个点都在烘焙范围内：直接复用
        if (built && navMeshData != null && ParamsMatch(builtParams, p) && Covers(from) && Covers(to))
            return true;

        // 上一次烘焙失败时稍微等一下再重试，避免每帧都烘焙
        if (buildFailed && ParamsMatch(builtParams, p)
            && Time.unscaledTime - lastBuildAttemptTime < FailedBuildRetryDelay)
            return false;

        return Build(from, to, p);
    }

    /// <summary>
    /// 计算从 from 到 to 的路径，结果写进 path 和 cornerBuffer（返回路点数量）。
    /// 返回 false 表示寻路不可用或没找到有效路径，调用方应退回直线追击。
    /// </summary>
    public static bool TryCalculatePath(Vector3 from, Vector3 to, NavMeshPath path, Vector3[] cornerBuffer,
        out int cornerCount, float maxSampleDistance)
    {
        cornerCount = 0;
        if (!IsReady || path == null || cornerBuffer == null) return false;

        // 敌人 / 玩家的位置不一定正好贴在 NavMesh 表面上（脚底、台阶、重力误差等），先投影到最近的可走点
        if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, maxSampleDistance, pathFilter)) return false;
        if (!NavMesh.SamplePosition(to, out NavMeshHit toHit, maxSampleDistance, pathFilter)) return false;

        path.ClearCorners();
        if (!NavMesh.CalculatePath(fromHit.position, toHit.position, pathFilter, path)) return false;
        if (path.status == NavMeshPathStatus.PathInvalid) return false;

        int count = path.GetCornersNonAlloc(cornerBuffer);
        if (count < 2) return false;

        cornerCount = count;
        return true;
    }

    private static bool Build(Vector3 from, Vector3 to, AgentParams p)
    {
        lastBuildAttemptTime = Time.unscaledTime;
        builtParams = p;

        ReleaseInstance();

        Bounds bounds = CalculateBounds(from, to, p);

        var markups = new List<NavMeshBuildMarkup>();
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);

        // 把玩家、敌人等角色自身的碰撞体从烘焙源里去掉，否则会在地面上挖出一个洞 / 把自己当成墙
        for (int i = sources.Count - 1; i >= 0; i--)
        {
            if (IsExcludedSource(sources[i]))
                sources.RemoveAt(i);
        }

        if (sources.Count == 0)
        {
            if (!warnedNoSources)
            {
                warnedNoSources = true;
                Debug.LogWarning("[Enemy_Navigation] 附近没有找到可用于烘焙 NavMesh 的碰撞体，敌人先用直线追击。");
            }
            buildFailed = true;
            return false;
        }

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(AgentTypeID);
        settings.agentTypeID = AgentTypeID;
        settings.agentRadius = p.radius;
        settings.agentHeight = p.height;
        settings.agentSlope = p.slope;
        settings.agentClimb = p.climb;
        settings.minRegionArea = 2f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = p.voxelSize;
        settings.overrideTileSize = true;
        settings.tileSize = TileSize;
        settings.buildHeightMesh = false;

        navMeshData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        if (navMeshData == null)
        {
            buildFailed = true;
            Debug.LogWarning("[Enemy_Navigation] 运行时烘焙 NavMesh 失败，敌人先用直线追击。");
            return false;
        }

        navMeshInstance = NavMesh.AddNavMeshData(navMeshData);
        if (!navMeshInstance.valid)
        {
            Object.Destroy(navMeshData);
            navMeshData = null;
            buildFailed = true;
            Debug.LogWarning("[Enemy_Navigation] 注册运行时 NavMesh 失败，敌人先用直线追击。");
            return false;
        }

        bakedBounds = bounds;
        pathFilter = new NavMeshQueryFilter
        {
            agentTypeID = AgentTypeID,
            areaMask = NavMesh.AllAreas
        };
        built = true;
        buildFailed = false;
        version++;
        return true;
    }

    private static Bounds CalculateBounds(Vector3 a, Vector3 b, AgentParams p)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);

        float halfExtent = Mathf.Clamp(distance * 0.5f + RegionPadding, MinRegionHalfExtent, MaxRegionHalfExtent);

        float minY = Mathf.Min(a.y, b.y) - VerticalPaddingBelow;
        float maxY = Mathf.Max(a.y, b.y) + p.height + VerticalPaddingAbove;

        Vector3 center = new Vector3((a.x + b.x) * 0.5f, (minY + maxY) * 0.5f, (a.z + b.z) * 0.5f);
        Vector3 size = new Vector3(halfExtent * 2f, maxY - minY, halfExtent * 2f);
        return new Bounds(center, size);
    }

    private static bool IsExcludedSource(NavMeshBuildSource source)
    {
        Component component = source.component;
        if (component == null) return false;

        Collider col = component as Collider;
        if (col != null && (col.isTrigger || !col.enabled))
            return true;

        // 角色（玩家 / 敌人 / 其它带 CharacterController 的角色）不是静态障碍，不能烘焙进 NavMesh
        if (component.GetComponentInParent<CharacterController>() != null)
            return true;

        Transform t = component.transform;
        while (t != null)
        {
            if (t.CompareTag("Player")) return true;
            if (t.GetComponent<Enemy_>() != null) return true;
            t = t.parent;
        }
        return false;
    }

    private static bool Covers(Vector3 worldPos)
    {
        return worldPos.x >= bakedBounds.min.x + BoundsEdgeMargin && worldPos.x <= bakedBounds.max.x - BoundsEdgeMargin
            && worldPos.z >= bakedBounds.min.z + BoundsEdgeMargin && worldPos.z <= bakedBounds.max.z - BoundsEdgeMargin;
    }

    private static bool ParamsMatch(AgentParams a, AgentParams b)
    {
        return Mathf.Approximately(a.radius, b.radius)
            && Mathf.Approximately(a.height, b.height)
            && Mathf.Approximately(a.climb, b.climb)
            && Mathf.Approximately(a.slope, b.slope)
            && Mathf.Approximately(a.voxelSize, b.voxelSize);
    }
}
