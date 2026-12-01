using System;
using System.IO;
using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

public static class JobDiscoveryStorage
{
    private static string SavePath =>
        Path.Combine(Application.persistentDataPath, "jobDiscoveries.json");

    public static bool TryLoad(out JobDiscoverySaveData data)
    {
        data = null;
        try
        {
            var root = JObject.Parse(File.ReadAllText(SavePath));
            if (!(root["characters"] is JArray characters))
                throw new InvalidDataException("전직 발견 목록이 없습니다.");

            var merged = new JobDiscoverySaveData();
            var byCharacter = new Dictionary<int, CharacterJobDiscoveries>();

            foreach (var entry in characters)
            {
                if (!(entry is JObject row) ||
                    row["characterId"]?.Type != JTokenType.Integer ||
                    !(row["discoveredJobIds"] is JArray jobs))
                {
                    throw new InvalidDataException("캐릭터 ID 또는 전직 목록이 잘못됐습니다.");
                }

                int characterId = (int)row["characterId"];
                if (!byCharacter.TryGetValue(characterId, out var record))
                {
                    record = new CharacterJobDiscoveries { characterId = characterId };
                    byCharacter.Add(characterId, record);
                    merged.characters.Add(record);
                }

                foreach (var job in jobs)
                {
                    if (job.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)job))
                        throw new InvalidDataException($"캐릭터 {characterId}의 전직 ID가 잘못됐습니다.");

                    string jobId = (string)job;
                    if (!record.discoveredJobIds.Contains(jobId))
                        record.discoveredJobIds.Add(jobId);
                }
            }

            data = merged;
            return true;
        }
        catch (FileNotFoundException)
        {
            data = new JobDiscoverySaveData();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[JobDiscovery] 기록 로드 실패: {e.Message}");
            return false;
        }
    }

    public static bool TrySave(JobDiscoverySaveData data)
    {
        if (data == null) return false;

        string path = SavePath;
        string temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[JobDiscovery] 기록 저장 실패: {e.Message}");
            return false;
        }
    }
}