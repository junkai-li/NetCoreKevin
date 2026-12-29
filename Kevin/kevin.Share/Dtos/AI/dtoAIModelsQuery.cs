using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// AI模型分页查询参数
    /// </summary>
    public class dtoAIModelsQuery : dtoPagePar<string>
    {
        [Description("模型类型：1Chat 2Embedding 4Rerank 8ImageGeneration 16AudioUnderstanding")]
        public int? AIModelType { get; set; }

        [Description("AI类型")]
        public int? AIType { get; set; }

        [Description("创建人姓名")]
        public string? CreateUser { get; set; }
    }
}
