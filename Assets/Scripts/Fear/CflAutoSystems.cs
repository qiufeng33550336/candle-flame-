using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 给带 Player 的玩法场景自动装上纯代码系统：黑暗机制 + 开场对话 1。
/// 开场对话（OpeningDialogue1.cs）场景一加载就自己播，不用在场景里挂组件。
/// 这样不用改场景文件（场景正由主人在 Unity 里开着），也不怕别的场景没有玩家误装。
/// 之后要是把组件手工挂到场景物体上了，这里会自动跳过，不会出现两份。
/// </summary>
public static class CflAutoSystems
{
    /// <summary>场景里放一个叫这个名字的空物体：它的位置/朝向就是玩家出生点（PAW 的同名约定）。</summary>
    public const string SpawnPointName = "PlayerSpawnPoint";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        // 每次进 Play 都先摘再挂，避免关闭域重载时重复订阅。
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 兜底：编辑器里直接在手感场景按 Play 且 sceneLoaded 没覆盖到初始场景时，也能装上。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallForActiveScene()
    {
        Install(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        Install(scene);
    }

    private static void Install(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        // 主菜单没有玩家，不装。玩法场景才有 Tag = Player。
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        ApplySpawnPoint(player);

        if (Object.FindObjectOfType<DarknessFearSystem>(true) == null)
            new GameObject("Darkness Fear System").AddComponent<DarknessFearSystem>();

        if (Object.FindObjectOfType<OpeningDialogue1>(true) == null)
            new GameObject("Opening Dialogue 1").AddComponent<OpeningDialogue1>();
    }

    private static void ApplySpawnPoint(GameObject player)
    {
        GameObject spawnGo = GameObject.Find(SpawnPointName);
        if (spawnGo == null) return;

        Transform spawn = spawnGo.transform;
        CharacterController cc = player.GetComponent<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;

        Vector3 euler = spawn.eulerAngles;
        player.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
        player.transform.position = spawn.position;

        if (cc != null) cc.enabled = ccWasEnabled;

        // 出生点绕 X 的旋转（可选）当俯仰角；绕 Z 不用。
        Camera cam = player.GetComponentInChildren<Camera>(true);
        if (cam != null)
        {
            float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
        PlayerLook look = player.GetComponent<PlayerLook>();
        if (look != null) look.SyncViewAngles();
        Physics.SyncTransforms();
    }
}
