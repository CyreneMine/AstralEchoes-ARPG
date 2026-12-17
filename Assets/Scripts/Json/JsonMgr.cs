using System.IO;
using Newtonsoft.Json;
using UnityEngine;

public enum JsonType
{
    JsonUtility,
    NewtonsoftJson,
}
public class JsonMgr
{
    private static JsonMgr instance = new JsonMgr();
    public static JsonMgr Instance => instance;
    private JsonMgr() {}

    public void SaveData(object data,string fileName, JsonType jsonType = JsonType.NewtonsoftJson)
    {
        string path = Application.persistentDataPath +$"/{fileName}.json";
        // 取出路径中的文件夹部分，例如 .../Character/Player
        string directory = Path.GetDirectoryName(path);
        // 文件夹不存在就创建，包括中间缺少的每一层；已经存在就什么也不做
        Directory.CreateDirectory(directory);
        string jsonStr = "";
        switch (jsonType)
        {
            case JsonType.NewtonsoftJson:
                jsonStr = JsonConvert.SerializeObject(data);
                break;
            case JsonType.JsonUtility:
                jsonStr = JsonUtility.ToJson(data);
                break;
        }
        File.WriteAllText(path,jsonStr);
    }
    
    public T LoadData<T>(string fileName, JsonType jsonType = JsonType.NewtonsoftJson) where T : new()
    {
        string path = Application.streamingAssetsPath + $"/{fileName}.json";
        if (!File.Exists(path))
            path = Application.persistentDataPath +$"/{fileName}.json";
        if (!File.Exists(path))
            return new T();
        T data = default(T);
        switch (jsonType)
        {
            case JsonType.NewtonsoftJson:
                data = JsonConvert.DeserializeObject<T>(File.ReadAllText(path));
                break;
            case JsonType.JsonUtility:
                data = JsonUtility.FromJson<T>(File.ReadAllText(path));
                break;
        }
        return data;
    }
}
