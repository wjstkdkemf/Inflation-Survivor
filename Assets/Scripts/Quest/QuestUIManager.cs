using UnityEngine;
using System.Collections.Generic;
using TMPro;

public class QuestUIManager : MonoBehaviour
{
    [Header("UI Slots")]
    public QuestSlotUI mainQuestSlot;        // 메인 퀘스트 슬롯 (1개)
    public List<QuestSlotUI> subQuestSlots;  // 서브 퀘스트 슬롯들 (2개)

    /*private void Start()
    {
        //RefreshAllQuestUI();
    }*/
    private void OnEnable()
    {
        RefreshAllQuestUI();
    }

    public void RefreshAllQuestUI()
    {
        if(!CheckNullComponent())
            return;

        var mainData = QuestManager.Instance.currentMainQuest;
        if (mainData != null)
        {
            var so = QuestManager.Instance.GetQuestSO(mainData.questID);
            mainQuestSlot.gameObject.SetActive(true);
            mainQuestSlot.SetupSlot(mainData, so, true);
        }
        else
        {
            mainQuestSlot.gameObject.SetActive(false);
        }

        var subDataList = QuestManager.Instance.currentSubQuests;
        for (int i = 0; i < subQuestSlots.Count; i++)
        {
            if(subQuestSlots[i] == null)
                continue;
                
            if (i < subDataList.Count)
            {
                var so = QuestManager.Instance.GetQuestSO(subDataList[i].questID);
                subQuestSlots[i].gameObject.SetActive(true);
                subQuestSlots[i].SetupSlot(subDataList[i], so, false);
            }
            else
            {
                subQuestSlots[i].gameObject.SetActive(false);
            }
        }
    }
    private bool CheckNullComponent()
    {
        if (QuestManager.Instance == null
        || QuestManager.Instance.currentSubQuests == null
        || subQuestSlots == null
        || mainQuestSlot == null)
        {
            DevLog.Log("퀘스트 UI 매니저 연결 체크");
            return false;
        }

        return true;
    }
}