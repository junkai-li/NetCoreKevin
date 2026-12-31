using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace kevin.Domain.Interfaces.IServices.AI
{
    public interface IAIFileToolService
    {
        [Description("保存文件到远程文件服务器并登记文件记录、关联当前对话。本地文件地址和文件内容二选一（必须有一个必填），返回固定JSON格式：{\"type\":\"file_link\",\"fileName\":\"文件名\",\"url\":\"远程访问URL\"} 或以 ❌ 开头的错误信息。")]
        Task<string> SaveFileContent([Description("文件名称如（xx.html,xx.txt）支持各种文件类型")][Required] string fileName, [Description("本地文件地址")] string? basePath = null, [Description("文件数据内容")] string? content = null);

        [Description("站内预览模式：保存文件到服务器并登记文件记录关联当前对话，仅用于前端对话内站内预览，不返回远程url。本地文件地址和文件内容二选一（必须有一个必填），返回固定JSON格式：{\"type\":\"file_preview\",\"fileId\":\"文件ID\",\"fileName\":\"文件名\"} 或以 ❌ 开头的错误信息。")]
        Task<string> SaveFileContentPreview([Description("文件名称如（xx.html,xx.txt）支持各种文件类型")][Required] string fileName, [Description("本地文件地址")] string? basePath = null, [Description("文件数据内容")] string? content = null);
    }
}
