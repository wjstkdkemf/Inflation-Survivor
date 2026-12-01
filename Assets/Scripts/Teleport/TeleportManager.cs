
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public class TeleportManager : MonoBehaviour
{
    public static TeleportManager Instance;
    private const int CurrentTeleportSaveVersion = 1;
    private static readonly List<TeleportZoneData> EmptyZoneGroups = new List<TeleportZoneData>();

    public string startPointName = "StartPoint";
    public string startMapName = "StartMap";

    [Header("중앙 데이터베이스")]
    public TeleportDatabase database; // 인스펙터에서 만든 Database 에셋을 연결
    [Header("플레이어 진행도")]
    private TeleportSaveData saveData; // 세이브 파일에서 불러온 실제 잠금 해제 현황

    private bool canWriteTeleportSave;
    private List<TeleportPoint> teleportPoints;
    private string saveFilePath;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            teleportPoints = new List<TeleportPoint>();
            saveData = new TeleportSaveData();
            InitializeSaveFilePath();
            //LoadData();
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    public void Start()
    {
        
    }
    public void RegisterPoint(TeleportPoint point)
    {
        if (point == null)
            return;

        EnsureRuntimeData();

        if(!IsPointUnlocked(point.teleportPointName))
        {
            DevLog.Log(point.teleportPointName);
            UnlockPoint(point.teleportPointName);
        }

        if (!teleportPoints.Contains(point))
            teleportPoints.Add(point);
    }
    public void UnRegisterPoint(TeleportPoint point)
    {
        if (point == null || teleportPoints == null)
            return;

        teleportPoints.Remove(point);
    }
    public void ResetPoints()
    {
        EnsureRuntimeData();
        teleportPoints.Clear();
    }

    public void TeleportPlayer(GameObject player,string newMapName ,string teleportPointName)
    {
        if (player == null)
            return;

        EnsureRuntimeData();
        TeleportPoint destination = teleportPoints.FirstOrDefault(point => point.teleportPointName == teleportPointName);

        if (destination != null)
        {
            player.transform.position = destination.transform.position;
            Teleporter teleporter = player.GetComponent<Teleporter>();
            if (teleporter != null)
            {
                teleporter.SetFloorInfo(
                    destination.floorIndex,
                    destination.targetLayerName,
                    destination.targetSortingName,
                    destination.targetSortingOrder
                );
            }
        }
        else
        {
            if (MainMapManager.Instance != null)
                MainMapManager.Instance.ChangeMap(newMapName, teleportPointName);
        }
    }

    public void SetInitialSpawnPoint()//GameObject player
    {
        if (MainMapManager.Instance != null)
            MainMapManager.Instance.InitializeMap(startMapName, startPointName);
        //TeleportPlayer(player, startPointName);
    }

    public List<TeleportPoint> GetTeleportPoints()
    {
        EnsureRuntimeData();
        return teleportPoints;
    }

    public void SetName(string Mapname, string pointName)//버튼에 넣을것
    {
        startMapName = Mapname;
        startPointName = pointName;
    }

    // --- UI가 호출할 함수 ---
    public List<TeleportZoneData> GetAllTeleportData()
    {
        // 텔레포트 UI가 이 함수를 호출해 '모든' 포인트 목록을 받아갑니다.
        if (database == null || database.allZoneGroups == null)
            return EmptyZoneGroups;

        return database.allZoneGroups;
    }
    public bool IsPointUnlocked(string pointID)
    {
        if (string.IsNullOrEmpty(pointID))
            return false;

        EnsureRuntimeData();

        // 1. ScriptableObject의 기본 잠금 해제 상태 확인
        // (데이터 에셋 자체의 isUnlocked가 true라면 기본 해제된 것)
        TeleportData data = GetAllTeleportData()
                            .Where(group => group != null && group.pointsInZone != null)
                            .SelectMany(group => group.pointsInZone)
                            .FirstOrDefault(point => point != null && point.targetSpawnPointID == pointID);
        if (data != null && data.isUnlocked)
        {
            return true;
        }

        // 2. 세이브 파일(saveData)에서 플레이어가 해제했는지 확인
        return saveData.unlockedPoints.TryGetValue(pointID, out bool unlocked) && unlocked;
    }
    public void UnlockPoint(string pointID)
    {
        if (!canWriteTeleportSave || string.IsNullOrEmpty(pointID)) return;

        EnsureRuntimeData();

        if (!IsPointUnlocked(pointID))
        {
            saveData.unlockedPoints[pointID] = true;
            SaveData(); // 상태 변경 후 즉시 파일로 저장
            DevLog.Log($"포인트 잠금 해제 및 저장: {pointID}");
        }
    }

    public void SaveTeleportData(TeleportSaveData data)
    {
        if (!canWriteTeleportSave || data == null) return;
        
        RepairTeleportSaveData(data);
        InitializeSaveFilePath();

        data.saveVersion = CurrentTeleportSaveVersion;
        data.appVersion = Application.version;
        string json = JsonUtility.ToJson(data);
        File.WriteAllText(saveFilePath, json);
        DevLog.Log("텔레포트 데이터 저장 완료.");
    }
    private bool TryLoadTeleportData(out TeleportSaveData loaded)
    {
        loaded = null;
        InitializeSaveFilePath();

        try
        {
            string json = File.ReadAllText(saveFilePath);
            var root = Newtonsoft.Json.Linq.JObject.Parse(json);
            var keys = root["unlockedPointKeys"] as Newtonsoft.Json.Linq.JArray;
            var values = root["unlockedPointValues"] as Newtonsoft.Json.Linq.JArray;

            if (keys == null || values == null || keys.Count != values.Count)
                throw new InvalidDataException("텔레포트 해금 목록의 형식이 올바르지 않습니다.");

            var seen = new HashSet<string>();
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].Type != Newtonsoft.Json.Linq.JTokenType.String ||
                    string.IsNullOrWhiteSpace((string)keys[i]) ||
                    !seen.Add((string)keys[i]) ||
                    values[i].Type != Newtonsoft.Json.Linq.JTokenType.Boolean)
                    throw new InvalidDataException($"해금 목록의 {i}번째 항목이 올바르지 않습니다.");
            }

            var data = JsonUtility.FromJson<TeleportSaveData>(json);
            if (data == null || data.saveVersion > CurrentTeleportSaveVersion)
                throw new InvalidDataException("읽을 수 없는 텔레포트 저장 버전입니다.");

            RepairTeleportSaveData(data);
            loaded = data;
            return true;
        }
        catch (FileNotFoundException)
        {
            loaded = new TeleportSaveData();
            return true;
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[TeleportManager] 해금 기록을 읽지 못해 원본을 보호합니다: {exception.Message}");
            return false;
        }
    }
    private void SaveData()
    {
       EnsureRuntimeData();
       SaveTeleportData(saveData);
    }

    public void LoadData()
    {
        canWriteTeleportSave = false;

        if (!TryLoadTeleportData(out var loaded))
            return;

        saveData = loaded;
        canWriteTeleportSave = true;

        foreach (var point in teleportPoints)
        {
            if (point != null)
                UnlockPoint(point.teleportPointName);
        }
    }

    private void RepairTeleportSaveData(TeleportSaveData data)
    {
        if (data.saveVersion <= 0)
        {
            data.saveVersion = 1;
            data.appVersion = string.IsNullOrEmpty(data.appVersion) ? "Legacy" : data.appVersion;
        }

        if (data.saveVersion > CurrentTeleportSaveVersion)
        {
            Debug.LogWarning($"[TeleportManager] Teleport save version {data.saveVersion} is newer than supported version {CurrentTeleportSaveVersion}. Loading with best effort.");
        }

        if (data.unlockedPoints == null)
        {
            data.unlockedPoints = new Dictionary<string, bool>();
        }
    }

    public void ResetDataForNewGame()
    {
        saveData = new TeleportSaveData();
        InitializeSaveFilePath();

        if (File.Exists(saveFilePath))
        {
            File.Delete(saveFilePath);
        }

        canWriteTeleportSave = true;
        SaveData();
        DevLog.Log("[TeleportManager] Teleport data reset for new game.");
    }

    private void EnsureRuntimeData()
    {
        if (teleportPoints == null)
            teleportPoints = new List<TeleportPoint>();

        if (saveData == null)
            saveData = new TeleportSaveData();

        RepairTeleportSaveData(saveData);
        InitializeSaveFilePath();
    }

    private void InitializeSaveFilePath()
    {
        if (string.IsNullOrEmpty(saveFilePath))
            saveFilePath = Path.Combine(Application.persistentDataPath, "teleport.json");
    }
}
