using Newtonsoft.Json;
using System.IO;

namespace ZapLib.Json
{
    /// <summary>
    /// Json 資料檢視輔助工具
    /// </summary>
    public class JsonReader
    {
        /// <summary>
        /// 提供對 JSON 文本數據的快速、非緩存、僅單向訪問的串流讀取器
        /// </summary>
        protected JsonTextReader JReader { get; set; }

        /// <summary>
        /// 將 Json 字串以串流方式，快速解析成允許索引存取的結構，如果無法解析將回傳 null
        /// </summary>
        /// <param name="json">Json 格式的字串</param>
        /// <returns>允許索引存取的資料結構</returns>
        public IJsonTuple Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            using (StringReader sr = new StringReader(json))
            using (JsonTextReader reader = new JsonTextReader(sr))
            {
                JReader = reader;
                try
                {
                    if (JReader.Read())
                    {
                        switch (JReader.TokenType)
                        {
                            case JsonToken.StartObject:
                                return BuildObject();
                            case JsonToken.StartArray:
                                return BuildArray();
                            case JsonToken.Integer:
                            case JsonToken.Float:
                            case JsonToken.String:
                            case JsonToken.Boolean:
                            case JsonToken.Date:
                            case JsonToken.Bytes:
                                return new ValueTuple(JReader.Value);
                            case JsonToken.Null:
                            case JsonToken.Undefined:
                                return new ValueTuple(null);
                            default:
                                return null;
                        }
                    }
                }
                catch
                {
                    return null;
                }
                finally
                {
                    JReader = null;
                }
            }
            return null;
        }

        private ObjectTuple BuildObject()
        {
            ObjectTuple data = new ObjectTuple();
            string key = null;

            while (JReader.Read())
            {
                switch (JReader.TokenType)
                {
                    case JsonToken.EndObject:
                        return data;
                    case JsonToken.PropertyName:
                        key = JReader.Value?.ToString();
                        if (key != null) data[key] = new ValueTuple(null);
                        break;
                    case JsonToken.Integer:
                    case JsonToken.Float:
                    case JsonToken.String:
                    case JsonToken.Boolean:
                    case JsonToken.Date:
                    case JsonToken.Bytes:
                        if (key != null) data[key] = new ValueTuple(JReader.Value);
                        key = null;
                        break;
                    case JsonToken.Null:
                    case JsonToken.Undefined:
                        if (key != null) data[key] = new ValueTuple(null);
                        key = null;
                        break;
                    case JsonToken.StartObject:
                        if (key != null) data[key] = BuildObject();
                        key = null;
                        break;
                    case JsonToken.StartArray:
                        if (key != null) data[key] = BuildArray();
                        key = null;
                        break;
                    case JsonToken.StartConstructor:
                        SkipConstructorToken();
                        key = null;
                        break;
                    case JsonToken.Comment:
                    case JsonToken.Raw:
                        break;
                    default:
                        return data;
                }
            }

            return data;
        }

        private ArrayTuple BuildArray()
        {
            ArrayTuple data = new ArrayTuple();

            while (JReader.Read())
            {
                switch (JReader.TokenType)
                {
                    case JsonToken.EndArray:
                        return data;
                    case JsonToken.Integer:
                    case JsonToken.Float:
                    case JsonToken.String:
                    case JsonToken.Boolean:
                    case JsonToken.Date:
                    case JsonToken.Bytes:
                        data.Value().Add(new ValueTuple(JReader.Value));
                        break;
                    case JsonToken.Null:
                    case JsonToken.Undefined:
                        data.Value().Add(new ValueTuple(null));
                        break;
                    case JsonToken.StartObject:
                        data.Value().Add(BuildObject());
                        break;
                    case JsonToken.StartArray:
                        data.Value().Add(BuildArray());
                        break;
                    case JsonToken.StartConstructor:
                        SkipConstructorToken();
                        break;
                    case JsonToken.Comment:
                    case JsonToken.Raw:
                        break;
                    default:
                        return data;
                }
            }

            return data;
        }

        private void SkipConstructorToken()
        {
            while (JReader.Read())
            {
                if (JReader.TokenType == JsonToken.EndConstructor) break;
            }
        }
    }
}
