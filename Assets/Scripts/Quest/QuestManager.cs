using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.IO;
using InventorySystem;

[System.Serializable]
public class QuestProgressData
{
    public string questID;
    public List<int> currentCounts; // 다중 조건의 현재 진행도를 순서대로 저장
    public bool isCompleted;
    public bool isClaimed;

    public void InitializeCounts(int conditionCount)
    {
        currentCounts = new List<int>(new int[conditionCount]);
    }
}

[System.Serializable]
public class QuestSaveData
{
    public int saveVersion;
    public string appVersion;
    public QuestProgressData mainQuest;
    public bool mainQuestIsCompleted;
    public List<QuestProgressData> activeSubQuests = new List<QuestProgressData>();
}

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;
    private const int CurrentQuestSaveVersion = 1;

    [Header("Database")]
    public List<QuestDataSO> questDatabase; // 게임 내 모든 퀘스트 SO 리스트를 드래그 앤 드롭

    [Header("Current Progress Slots")]
    public string currentRegionID = "Village"; // 현재 지역 ID (반복 퀘스트 할당용)
    private string recentlyClaimedQuestID = ""; // 똑같은 퀘스트가 연속으로 등장하지 않도록 조정.
    public QuestProgressData currentMainQuest;
    public List<QuestProgressData> currentSubQuests = new List<QuestProgressData>();

    public bool mainQuestLineCompleted;
    private string saveFilePath;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            saveFilePath = Path.Combine(Application.persistentDataPath, "quest_progress.json");
            DontDestroyOnLoad(gameObject);
            //LoadQuestData();
        }
        else Destroy(gameObject);
    }
    private void OnEnable()
    {
        GlobalEventManager.OnEnemyKilled += HandleEnemyKilled;
        GlobalEventManager.OnEncounterCleared += HandleEncounterCleared;
        GlobalEventManager.OnItemCollected += HandleItemCollected;
    }

    private void OnDisable()
    {
        GlobalEventManager.OnEnemyKilled -= HandleEnemyKilled;
        GlobalEventManager.OnEncounterCleared -= HandleEncounterCleared;
        GlobalEventManager.OnItemCollected -= HandleItemCollected;
    }

    /// <summary>
    /// 현재 지역의 서브 퀘스트를 최대 개수(2개)까지 채웁니다.
    /// </summary>
    public bool FillSubQuests()
    {
        int before = currentSubQuests.Count;
        if (before >= 2) return false;

        FillSubQuestsInMemory();
        return currentSubQuests.Count > before;
    }
    public void FillSubQuestsInMemory()
    {
        var pool = questDatabase.Where(q => 
        q.regionID == currentRegionID && 
        !q.isMainQuest && 
        !GameProgressManager.Instance.IsUnlocked(q.questID) &&
        q.questID != recentlyClaimedQuestID &&
        currentSubQuests.All(sq => sq.questID != q.questID) // 이미 진행 중인 퀘스트 제외
        ).ToList();

        int needed = 2 - currentSubQuests.Count;
        if (needed <= 0) return;

        for (int i = 0; i < needed; i++)
        {
            if (pool.Count == 0) break;

            int totalWeight = pool.Sum(q => q.weight);
            int randomValue = Random.Range(0, totalWeight);
            int currentWeightSum = 0;

            QuestDataSO selected = null;

            foreach (var q in pool)
            {
                currentWeightSum += q.weight;
                if (randomValue < currentWeightSum)
                {
                    selected = q;
                    break;
                }
            }

            if (selected != null)
            {
                QuestProgressData newQuest = new QuestProgressData {
                    questID = selected.questID,
                    isCompleted = false
                };
                newQuest.InitializeCounts(selected.conditions.Count);
                
                currentSubQuests.Add(newQuest);
                pool.Remove(selected); // 중복 당첨 방지
                
                Debug.Log($"[{selected.rarity}] 등급 퀘스트 할당: {selected.questName}");
            }
        }

        recentlyClaimedQuestID = "";
    }

    public void AssignRandomSubQuests(string regionID)
    {
        currentRegionID = regionID;
        currentSubQuests.Clear();
        FillSubQuests();
    }

    public void AssignMainQuest(string questID)
    {
        QuestDataSO data = GetQuestSO(questID);
        if (data != null)
        {
            currentMainQuest = new QuestProgressData { questID = questID, isCompleted = false };
            currentMainQuest.InitializeCounts(data.conditions.Count);
        }
        else
        {
            Debug.LogError($"퀘스트 데이터 '{questID}'를 찾을 수 없습니다. DB를 확인하세요.");
        }
    }

    private void HandleEnemyKilled(string enemyID)
    {
        ProcessEvent(QuestType.KillEnemy, enemyID, currentMainQuest);

        foreach (var quest in currentSubQuests)
        {
            ProcessEvent(QuestType.KillEnemy, enemyID, quest);
        }
    }

    private void HandleEncounterCleared()
    {
        ProcessEvent(QuestType.ClearEncounter, "", currentMainQuest);
        foreach (var quest in currentSubQuests) ProcessEvent(QuestType.ClearEncounter, "", quest);
    }
    private void HandleItemCollected(string itemID)
    {
        ProcessEvent(QuestType.CollectItem, itemID, currentMainQuest);

        foreach (var quest in currentSubQuests)
            ProcessEvent(QuestType.CollectItem, itemID, quest);
    }
    private void ProcessEvent(QuestType type, string targetID, QuestProgressData quest)
    {
        if (quest == null || quest.isCompleted) return;

        QuestDataSO data = GetQuestSO(quest.questID);
        if (data == null) return;

        bool isUpdated = false;

        for (int i = 0; i < data.conditions.Count; i++)
        {
            var cond = data.conditions[i];
            
            if (cond.questType == type && (string.IsNullOrEmpty(cond.targetID) || cond.targetID == targetID))
            {
                if (quest.currentCounts[i] < cond.targetAmount)
                {
                    quest.currentCounts[i]++;
                    isUpdated = true;
                }
            }
        }

        if (isUpdated)
        {
            CheckCompletion(quest, data);
        }
    }

    private void CheckCompletion(QuestProgressData quest, QuestDataSO data)
    {
        bool allClear = true;

        for (int i = 0; i < data.conditions.Count; i++)
        {
            if (quest.currentCounts[i] < data.conditions[i].targetAmount)
            {
                allClear = false;
                break;
            }
        }

        if (allClear)
        {
            quest.isCompleted = true;
            Debug.Log($"🎉 퀘스트 완료 대기 중: {data.questName}");
        }
    }

    public void ClaimReward(QuestProgressData quest)
    {
        if (quest == null || !quest.isCompleted || quest.isClaimed) return;
        if (quest != currentMainQuest && !currentSubQuests.Contains(quest)) return;

        QuestDataSO data = GetQuestSO(quest.questID);
        if (data == null) return;
        if (InventoryManager.Instance == null || InventoryController.instance == null ||
            PlayerStats.Instance == null || SaveLoadManager.Instance == null ||
            !SaveLoadManager.Instance.CanSaveGame())
        {
            Debug.LogWarning("[QuestManager] Reward services are not ready. Reward remains unclaimed.");
            return;
        }

        // Resolve random items once, before awarding anything. Retries use these item identities.
        var items = new Dictionary<string, int>();
        var pending = InventoryManager.Instance.GetInventoryData();
        long gold = 0;
        foreach (QuestReward reward in data.rewards)
        {
            if (reward == null || reward.amount <= 0) continue;
            if (reward.rewardType == RewardType.Gold)
            {
                if (reward.amount > long.MaxValue - gold) return;
                gold += reward.amount;
            }
            else if (reward.rewardType == RewardType.Item)
            {
                LootTableItem drop = reward.lootTable != null ? reward.lootTable.QuestDrop() : null;
                ItemObject itemObject = drop?.itemPrefab != null ? drop.itemPrefab.GetComponent<ItemObject>() : null;
                if (itemObject == null || itemObject.itemData == null || string.IsNullOrEmpty(itemObject.itemData.itemName))
                {
                    Debug.LogError("[QuestManager] Invalid item reward. Reward remains unclaimed.");
                    return;
                }
                string itemName = itemObject.itemData.itemName;
                items.TryGetValue(itemName, out int amount);
                pending.TryGetValue(itemName, out int stored);
                if ((long)amount + stored + reward.amount > int.MaxValue) return;
                items[itemName] = amount + reward.amount;
            }
        }
        if (gold > long.MaxValue - System.Math.Max(0L, PlayerStats.Instance.GoldAmount)) return;

        quest.isClaimed = true;
        foreach (var item in items)
            InventoryManager.Instance.AddItem(item.Key, item.Value);
        PlayerStats.Instance.AddGold(gold);
        InventoryManager.Instance.RestoreInventoryTo(InventoryController.InventoryName);
        //Debug.Log($"💰 보상 획득: {data.rewardGold} G");

        //GameProgressManager.Instance.Unlock($"Cleared_{data.questID}");
        if (!string.IsNullOrEmpty(data.unlockProgressID))
            GameProgressManager.Instance.TryMarkUnlocked(data.unlockProgressID);
            
        recentlyClaimedQuestID = quest.questID;

        if (quest == currentMainQuest)
        {
            AdvanceMainQuest(data);
        }
        else
        {
            currentSubQuests.Remove(quest);
            FillSubQuestsInMemory();
        }

        var saves = SaveLoadManager.Instance;
        int slot = saves.selectedIndex;

        if (!saves.TrySaveGame(slot))
        {
            LoadingManager.Instance?.ShowNotice(
                "Notice_RewardSaveFailed",
                () => saves != null && saves.TrySaveGame(slot));
        }
    }
    private void AdvanceMainQuest(QuestDataSO completedQuest)
    {
        QuestDataSO nextQuest = completedQuest.NextQuest;

        if (nextQuest == null)
        {
            currentMainQuest = null;
            mainQuestLineCompleted = true;
            return;
        }

        currentMainQuest = new QuestProgressData
        {
            questID = nextQuest.questID
        };
        currentMainQuest.InitializeCounts(nextQuest.conditions.Count);
        mainQuestLineCompleted = false;
    }
    public void SaveQuestData()
    {
        File.WriteAllText(saveFilePath, CaptureQuestJson());
    }

    public string CaptureQuestJson()
    {
        QuestSaveData data = new QuestSaveData {
            saveVersion = CurrentQuestSaveVersion,
            appVersion = Application.version,
            mainQuest = currentMainQuest,
            mainQuestIsCompleted = mainQuestLineCompleted,
            activeSubQuests = currentSubQuests
        };

        return JsonUtility.ToJson(data);
    }

    public void LoadQuestData()
    {
        if (File.Exists(saveFilePath))
        {
            string json = File.ReadAllText(saveFilePath);
            QuestSaveData data = null;

            try
            {
                data = JsonUtility.FromJson<QuestSaveData>(json);
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"[QuestManager] Failed to parse quest save data: {exception.Message}");
            }

            if (data == null)
            {
                Debug.LogWarning("[QuestManager] Quest save data is invalid. Starting with default quest data.");
                currentMainQuest = null;
                currentSubQuests = new List<QuestProgressData>();
            }
            else
            {
                RepairQuestSaveData(data);
            
                currentMainQuest = data.mainQuest;
                currentSubQuests = data.activeSubQuests;
                mainQuestLineCompleted = data.mainQuestIsCompleted;
            }
        }

        if (!mainQuestLineCompleted &&
            (currentMainQuest == null ||
            string.IsNullOrEmpty(currentMainQuest.questID)))
        {
            AssignMainQuest("Main_Test");
        }
    }

    public bool TryRestoreQuestSnapshot(string json)
    {
        var data = JsonUtility.FromJson<QuestSaveData>(json);
        if (data == null || data.activeSubQuests == null) return false;
        RepairQuestSaveData(data);
        currentMainQuest = data.mainQuest;
        currentSubQuests = data.activeSubQuests;
        mainQuestLineCompleted = data.mainQuestIsCompleted;
        return true;
    }

    private void RepairQuestSaveData(QuestSaveData data)
    {
        if (data.saveVersion <= 0)
        {
            data.saveVersion = 1;
            data.appVersion = string.IsNullOrEmpty(data.appVersion) ? "Legacy" : data.appVersion;
        }

        if (data.saveVersion > CurrentQuestSaveVersion)
        {
            Debug.LogWarning($"[QuestManager] Quest save version {data.saveVersion} is newer than supported version {CurrentQuestSaveVersion}. Loading with best effort.");
        }

        if (data.activeSubQuests == null)
        {
            data.activeSubQuests = new List<QuestProgressData>();
        }
    }

    public void ResetQuestDataForNewGame()
    {
        recentlyClaimedQuestID = "";
        currentRegionID = "Village";
        currentMainQuest = null;
        currentSubQuests = new List<QuestProgressData>();

        if (File.Exists(saveFilePath))
        {
            File.Delete(saveFilePath);
        }

        AssignMainQuest("Main_Test");
        Debug.Log("[QuestManager] Quest data reset for new game.");
    }

    public QuestDataSO GetQuestSO(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return questDatabase.FirstOrDefault(q => q.questID == id);
    }
}
