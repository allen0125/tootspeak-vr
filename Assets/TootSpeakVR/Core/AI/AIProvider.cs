using System;
using System.Collections.Generic;
using System.Linq;

namespace TootSpeak.Core.AI
{
    public enum AIWireProtocol
    {
        OpenAICompatible,
        Anthropic
    }

    public sealed class AIEndpoint
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string BaseUrl = string.Empty;
        public string KeyHint = string.Empty;
        public bool IsMainland => Id == "cn";
    }

    public sealed class AIProviderPreset
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public AIWireProtocol Wire = AIWireProtocol.OpenAICompatible;
        public string BaseUrl = string.Empty;
        public List<AIEndpoint> Endpoints = new List<AIEndpoint>();
        public string DefaultModel = string.Empty;
        public bool KeyRequired = true;
        public string Note = string.Empty;

        public static bool PrefersMainland =>
            System.Globalization.CultureInfo.CurrentCulture.Name.EndsWith("-CN", StringComparison.OrdinalIgnoreCase)
            || System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName == "CN";

        public AIEndpoint DefaultEndpoint =>
            Endpoints.FirstOrDefault(e => e.IsMainland == PrefersMainland) ?? Endpoints.FirstOrDefault();

        public string DefaultBaseUrl => DefaultEndpoint?.BaseUrl ?? BaseUrl;

        public static readonly AIProviderPreset[] All =
        {
            new AIProviderPreset { Id = "openai", Name = "OpenAI", BaseUrl = "https://api.openai.com/v1", DefaultModel = "gpt-4o", KeyRequired = true, Note = "Create an API key at platform.openai.com; also supports GPT Realtime voice." },
            new AIProviderPreset { Id = "anthropic", Name = "Claude", Wire = AIWireProtocol.Anthropic, BaseUrl = "https://api.anthropic.com", DefaultModel = "claude-sonnet-4-5", KeyRequired = true },
            new AIProviderPreset
            {
                Id = "qwen", Name = "通义千问（阿里云百炼）",
                Endpoints =
                {
                    new AIEndpoint { Id = "cn", Name = "中国大陆", BaseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1", KeyHint = "在阿里云百炼（北京地域）创建 API Key" },
                    new AIEndpoint { Id = "global", Name = "国际", BaseUrl = "https://dashscope-intl.aliyuncs.com/compatible-mode/v1", KeyHint = "在 Model Studio（新加坡）创建 API Key" }
                },
                DefaultModel = "qwen-plus", KeyRequired = true, Note = "Supports Qwen-Omni-Realtime full-duplex voice in Mainland China."
            },
            new AIProviderPreset
            {
                Id = "doubao", Name = "豆包（火山方舟 / BytePlus）",
                Endpoints =
                {
                    new AIEndpoint { Id = "cn", Name = "中国大陆", BaseUrl = "https://ark.cn-beijing.volces.com/api/v3", KeyHint = "在火山方舟控制台创建 API Key；模型填写接入点 ID" },
                    new AIEndpoint { Id = "global", Name = "海外", BaseUrl = "https://ark.ap-southeast.bytepluses.com/api/v3", KeyHint = "在 BytePlus ModelArk 创建 API Key" }
                },
                DefaultModel = string.Empty, KeyRequired = true, Note = "Supports Doubao Realtime full-duplex voice."
            },
            new AIProviderPreset { Id = "deepseek", Name = "DeepSeek", BaseUrl = "https://api.deepseek.com", DefaultModel = "deepseek-chat", KeyRequired = true },
            new AIProviderPreset { Id = "glm", Name = "GLM（智谱 / Z.ai）", Endpoints =
            {
                new AIEndpoint { Id = "cn", Name = "中国大陆", BaseUrl = "https://open.bigmodel.cn/api/paas/v4", KeyHint = "在智谱开放平台 bigmodel.cn 创建 API Key" },
                new AIEndpoint { Id = "global", Name = "海外", BaseUrl = "https://api.z.ai/api/paas/v4", KeyHint = "在 z.ai 创建 API Key" }
            }, DefaultModel = "glm-4-flash", KeyRequired = true },
            new AIProviderPreset { Id = "siliconflow", Name = "硅基流动 / SiliconFlow", Endpoints =
            {
                new AIEndpoint { Id = "cn", Name = "中国大陆", BaseUrl = "https://api.siliconflow.cn/v1", KeyHint = "在 siliconflow.cn 创建 API Key" },
                new AIEndpoint { Id = "global", Name = "海外", BaseUrl = "https://api.siliconflow.com/v1", KeyHint = "在 siliconflow.com 创建 API Key" }
            }, DefaultModel = string.Empty, KeyRequired = true },
            new AIProviderPreset { Id = "custom", Name = "自定义 OpenAI 兼容接口", BaseUrl = "http://localhost:11434/v1", DefaultModel = string.Empty, KeyRequired = false }
        };

        public static AIProviderPreset Preset(string id) => All.FirstOrDefault(p => p.Id == id) ?? All.Last();
    }

    public sealed class AIProviderConfig
    {
        public string BaseUrl = string.Empty;
        public string Model = string.Empty;
        public AIWireProtocol Wire = AIWireProtocol.OpenAICompatible;
        public bool JsonMode = true;
    }
}
