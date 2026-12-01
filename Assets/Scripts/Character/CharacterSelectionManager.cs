using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Newtonsoft.Json.Linq;

public class CharacterSelectionManager : MonoBehaviour
{
    public List<CharacterSelectionButton> characterButtons = new List<CharacterSelectionButton>();
    public static CharacterSelectionManager Instance { get; private set; }
  
    public GameObject panle;
    public TMP_Text nameText;
    public TMP_Text costText;
    public TMP_Text descriptionText;
    public TMP_Text skillName;
    public TMP_Text skillDescription;
    public StatTableUI baseStatTable;
    public StatTableUI levelUpStatTable;
    public StatPanelUI MainStatPanel;
    public StatPanelUI baseStatPanel;
    public StatPanelUI specialStatPanel;
    public GameObject BuyButtons;
    public GameObject ConfirmButton;
    public Image icon;
    public Image Skillicon;
    [SerializeField] private TMP_Text actionButtonLabel;
    [SerializeField] private UnityEngine.Localization.LocalizedString purchaseLabel;
    [SerializeField] private UnityEngine.Localization.LocalizedString confirmLabel;

    [SerializeField]private JobDataSO selectedTargetJob;
    private CharacterSelectionButton characterSelectionButton;

    [SerializeField] private StatIconDatabase statIconDatabase;
    [SerializeField] private List<CharacterScriptableObject> characterList; // List of CharacterScriptableObjects
    private string saveFilePath;
    private CharacterScriptableObject currentCharacterInfo;
    [SerializeField] private JobTreePanelUI jobTreePanel;
    public bool CanChangePurchases { get; private set; } // 구매 환불 -> 저장 허가

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        saveFilePath = Path.Combine(Application.persistentDataPath, "CharacterData.json");
        var cached = SaveLoadManager.Instance?.SessionPurchases;
        if (cached != null) ApplyPurchases(cached);
    }
    private void OnDestroy()
    {
        // 내가 현재 활성화된 인스턴스였다면, 파괴될 때 참조를 비워줌
        if (Instance == this)
        {
            Instance = null;
        }
    }
    private void Start()
    {
        foreach(CharacterSelectionButton button in characterButtons)
        {
            if (button != null)
                button.Initialize(this);
        }
        Invoke("delayedStart", .5f);
        
    }
    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        if (currentCharacterInfo != null && characterSelectionButton != null)
            SetInfo(currentCharacterInfo, characterSelectionButton);
    }

    void delayedStart()
    {
        if (characterButtons == null || characterButtons.Count == 0 || characterButtons[0] == null)
        {
            Debug.LogWarning("[CharacterSelectionManager] No character button is available for initial selection.");
            return;
        }

        characterButtons[0].Selected();
    }
    public void SetInfo(CharacterScriptableObject info,CharacterSelectionButton button)
    {
        if (info == null)
        {
            Debug.LogWarning("[CharacterSelectionManager] Cannot show character info because data is missing.");
            return;
        }

        if (currentCharacterInfo != info)
            selectedTargetJob = null;

        currentCharacterInfo = info;
        characterSelectionButton = button;
        if (panle != null)
            panle.SetActive(true);

        if (nameText != null)
            nameText.text = info.GetLocalizedName();

        if(descriptionText != null)
            descriptionText.text = info.GetLocalizedDescription();
        //costText.text = info.costPerLevel.ToString();
        if(icon != null)
            icon.sprite = info.IconSprite;

        List<StatEntry> baseStats = StatEntryFactory.FromCharacterBase(info , statIconDatabase);

        if(MainStatPanel != null)
        {
            ExtractionMainStat(baseStats);
        }
        
        if (baseStatTable != null)
        {
            baseStatTable.SetStats(baseStats);
        }
        else if (baseStatPanel != null)
        {
            baseStatPanel.SetStats(baseStats);
        }
        List<StatEntry> levelUpStats = StatEntryFactory.FromCharacterLevelUpBonus(info, statIconDatabase);
        if (levelUpStatTable != null)
        {
            levelUpStatTable.SetStats(levelUpStats);
        }
        else if (specialStatPanel != null)
        {
            specialStatPanel.SetStats(levelUpStats);
        }

        DrawSkillInfo();
        RefreshCharacterActionButton();
    }
    public void ExtractionMainStat(List<StatEntry> baseStats)
    {
        if (baseStats == null || MainStatPanel == null)
            return;

        List<StatEntry> mainStats = new List<StatEntry>();
        mainStats.Add(StatEntry.Header("character.section.main_stats", CharacterLocalization.Get("character.section.main_stats", "main_stats")));

        foreach (StatEntry entry in baseStats)
        {
            if(entry.StatKey == nameof(CharacterScriptableObject.BaseHP) 
            || entry.StatKey == nameof(CharacterScriptableObject.Damage)
            || entry.StatKey == nameof(CharacterScriptableObject.MovementSpeed)
            || entry.StatKey == nameof(CharacterScriptableObject.Armor)
            )
            {
                mainStats.Add(entry);
            }
        }
        MainStatPanel.SetStats(mainStats);
    }
    public void OpenJobTree()
    {
        jobTreePanel.Open(currentCharacterInfo, SetTargetJob);
    }

    private void SetTargetJob(JobDataSO job)
    {
        selectedTargetJob = job;
    }
    public void DrawSkillInfo()
    {
        if (currentCharacterInfo == null || currentCharacterInfo.startingWeapon == null)
        {
            if(Skillicon != null)
                Skillicon.sprite = null;
            if(skillName != null)
                skillName.text = string.Empty;
            if(skillDescription != null)
                skillDescription.text = string.Empty;
            return;
        }

        if(Skillicon != null)
            Skillicon.sprite = currentCharacterInfo.startingWeapon.Icon;
        if(skillName != null)
            skillName.text = currentCharacterInfo.startingWeapon.GetLocalizedTitle();
        if(skillDescription != null)
            skillDescription.text = currentCharacterInfo.startingWeapon.GetCurrentDescription();
    }
    public void DeselectOtherButtons()
    {
        foreach (CharacterSelectionButton button in characterButtons)
        {
            if (button != null && button.IsSelected)
                button.DeSelected();
        }
    }
    public void Purchase()
    {
        PurchaseCharacter(characterSelectionButton);
    }

    public void PurchaseCharacter(CharacterSelectionButton button)
    {
        if (PlayerStats.Instance == null || button == null || button.characterInfo == null || !CanChangePurchases ||
            !characterList.Contains(button.characterInfo))
        {
            Debug.LogWarning("[CharacterSelectionManager] Cannot purchase character because required data is missing.");
            return;
        }
        if (LoadScreenManager.Instance == null || button.characterInfo.purchased)
            return;
        if (PlayerStats.Instance.TrySpendGold(button.characterInfo.costPerLevel))
        {
            button.characterInfo.purchased = true;
            if (button.CardIcon != null)
                button.CardIcon.color = Color.white;
                
            RefreshCharacterActionButton();
            LoadScreenManager.Instance.SavePlayerAction();
        }
    }
    public CharacterPurchaseData[] CapturePurchases()
    {
        if (!CanChangePurchases || characterList == null || characterList.Count == 0)
            return null;
        var rows = new List<CharacterPurchaseData>();
        foreach (var character in characterList)
        {
            if (character == null) return null;
            rows.Add(new CharacterPurchaseData { characterId = character.Id, purchased = character.purchased });
        }
        return rows.ToArray();
    }

    public void ApplyPurchases(CharacterPurchaseData[] rows)
    {
        var values = new Dictionary<int, bool>();
        foreach (var row in rows) values.Add(row.characterId, row.purchased);
        foreach (var character in characterList)
        {
            if (character == null) continue;
            character.purchased = values.TryGetValue(character.Id, out var owned)
                ? owned : character.InitiallyPurchased;
        }
        CanChangePurchases = true;
        RefreshPurchaseIcons();
    }

    private void RefreshPurchaseIcons()
    {
        foreach (var button in characterButtons)
            if (button != null && button.CardIcon != null && button.characterInfo != null)
                button.CardIcon.color = button.characterInfo.purchased ? Color.white : Color.black;
        RefreshCharacterActionButton();
    }

    public void LoadLegacyPurchases()
    {
        CanChangePurchases = false;
        if (characterList == null || characterList.Count == 0) return;
        ApplyPurchases(System.Array.Empty<CharacterPurchaseData>());
        CanChangePurchases = false;

        var purchases = new Dictionary<string, bool>(System.StringComparer.Ordinal);
        try
        {
            var root = JObject.Parse(File.ReadAllText(saveFilePath));
            if (!(root["data"] is JArray entries))
                throw new InvalidDataException("data 배열이 없습니다.");

            foreach (var entry in entries)
            {
                if (!(entry is JObject row) ||
                    row["CharacterName"]?.Type != JTokenType.String ||
                    row["purchased"]?.Type != JTokenType.Boolean)
                    throw new InvalidDataException("캐릭터 이름 또는 구매 여부가 잘못됐습니다.");

                string name = (string)row["CharacterName"];
                if (string.IsNullOrWhiteSpace(name) || purchases.ContainsKey(name))
                    throw new InvalidDataException($"비어 있거나 중복된 캐릭터 이름: '{name}'");

                purchases.Add(name, (bool)row["purchased"]);
            }
        }
        catch (FileNotFoundException)
        {
            CanChangePurchases = true; // 최초 실행: 기본 캐릭터 상태 유지
            return;
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[CharacterSelectionManager] 구매 기록을 적용하지 않았습니다: {exception.Message}");
            return;
        }

        // 여기 도달했다면 모든 항목이 유효하다.
        foreach (var character in characterList)
        {
            if (character != null && !string.IsNullOrEmpty(character.CharacterName) &&
                purchases.TryGetValue(character.CharacterName, out bool purchased))
                character.purchased = purchased;
        }
        CanChangePurchases = true;
        RefreshPurchaseIcons();
    }

    public void ConfirmCharacter()
    {
        if (PlayerStats.Instance == null || characterSelectionButton == null || characterSelectionButton.characterInfo == null)
        {
            Debug.LogWarning("[CharacterSelectionManager] Cannot confirm character because required data is missing.");
            return;
        }
        if (!characterSelectionButton.characterInfo.purchased) 
            return;

        PlayerStats.Instance.SetCharacterSelection(characterSelectionButton.characterInfo.Id, selectedTargetJob);
        //SaveLoadManager.Instance.SettingMode(1);//세 게임
    }
    public void OnCharacterActionClicked()
    {
        var info = characterSelectionButton?.characterInfo;
        if (info == null) return;

        if (!info.purchased)
        {
            Purchase();
            return;
        }

        ConfirmCharacter();
    }
    private void RefreshCharacterActionButton()
    {
        if (ConfirmButton == null) return;

        var info = currentCharacterInfo;
        var stats = PlayerStats.Instance;
        bool show = info != null && stats != null &&
                    (info.purchased ||
                    (CanChangePurchases && stats.TryCanSpendGold(info.costPerLevel)));

        ConfirmButton.SetActive(show);
        if (!show || actionButtonLabel == null) return;

        actionButtonLabel.text = info.purchased
            ? confirmLabel.GetLocalizedString()
            : purchaseLabel.GetLocalizedString(info.costPerLevel);
    }

    public void ResetCharacters()
    {
        if (!CanChangePurchases) 
            return;
        if (characterList == null || characterList.Count == 0)
        {
            Debug.LogWarning("[CharacterSelectionManager] Cannot reset characters because character list is empty.");
            return;
        }

        foreach(var character in characterList)
        {
            if (character == null)
                continue;

            if (character.purchased == true)
            {
                if (PlayerStats.Instance != null)
                    PlayerStats.Instance.AddGold(character.costPerLevel);
            }

            character.purchased = false;
        }

        if (characterList[0] != null)
            characterList[0].purchased = true;

        foreach (CharacterSelectionButton button in characterButtons)
        {
            if (button != null)
                button.Initialize(this);
        }

        if (characterButtons != null && characterButtons.Count > 0 && characterButtons[0] != null)
        {
            if (characterButtons[0].CardIcon != null)
                characterButtons[0].CardIcon.color = Color.white;
            characterButtons[0].Selected();
        }

        LoadScreenManager.Instance?.SavePlayerAction();
    }
    public void CancelCharacterSelection()
    {
        selectedTargetJob = null;
    }
}
