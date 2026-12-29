using kevin.AI.AgentFramework.Const;
using kevin.AI.AgentFramework.TextLimits;

namespace Kevin.Unit.Test.Kevin.AI.AgentFramework
{
    /// <summary>
    /// CharLimits.TruncateToolResult 幂等回归测试：
    /// 同一条工具结果会经过工具侧截断、入库副本截断、历史重放截断多次处理，
    /// 截断提示词只能出现一份，不得叠加（否则工具返回里会看到重复的“数据量过大”提示）。
    /// </summary>
    public class CharLimitsTests
    {
        private const int Limit = 50;

        private static int CountOccurrences(string text, string token)
        {
            var count = 0;
            var index = 0;
            while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += token.Length;
            }
            return count;
        }

        [Fact]
        public void TruncateToolResult_WithinLimit_ReturnsTextUnchanged()
        {
            const string text = "短内容";

            var actual = CharLimits.TruncateToolResult(text, Limit);

            Assert.Equal(text, actual);
            Assert.DoesNotContain(SystemPrompt.ContentLimitPromptText, actual);
        }

        [Fact]
        public void TruncateToolResult_OverLimit_PrependsPromptOnce()
        {
            var actual = CharLimits.TruncateToolResult(new string('字', 200), Limit);

            Assert.StartsWith(SystemPrompt.ContentLimitPromptText, actual);
            Assert.Equal(1, CountOccurrences(actual, SystemPrompt.ContentLimitPromptText));
        }

        [Fact]
        public void TruncateToolResult_SecondPass_DoesNotRepeatPrompt()
        {
            // 工具侧截断 → 入库侧再截断：第二次不能把提示词再拼一遍
            var firstPass = CharLimits.TruncateToolResult(new string('字', 200), Limit);
            var secondPass = CharLimits.TruncateToolResult(firstPass, Limit);

            Assert.Equal(1, CountOccurrences(secondPass, SystemPrompt.ContentLimitPromptText));
            Assert.StartsWith(SystemPrompt.ContentLimitPromptText, secondPass);
        }

        [Fact]
        public void TruncateToolResult_StackedPromptFromStoredText_KeepsSinglePrompt()
        {
            // 存量数据：历史里已经叠了两份提示词，重新入库/重放时应收敛回一份
            var stacked = SystemPrompt.ContentLimitPromptText + SystemPrompt.ContentLimitPromptText + new string('字', 200);

            var actual = CharLimits.TruncateToolResult(stacked, Limit);

            Assert.Equal(1, CountOccurrences(actual, SystemPrompt.ContentLimitPromptText));
        }

        [Fact]
        public void StripContentLimitPrompt_RemovesAllLeadingPrompts()
        {
            var stacked = SystemPrompt.ContentLimitPromptText + SystemPrompt.ContentLimitPromptText + "正文";

            var actual = CharLimits.StripContentLimitPrompt(stacked);

            Assert.Equal("正文", actual);
        }

        [Fact]
        public void StripContentLimitPrompt_WithoutPrompt_ReturnsTextUnchanged()
        {
            Assert.Equal("正文", CharLimits.StripContentLimitPrompt("正文"));
            Assert.Equal("", CharLimits.StripContentLimitPrompt(null));
        }

        [Fact]
        public void TruncateToolResult_ZeroOrNegativeLimit_ReturnsTextUnchanged()
        {
            var text = SystemPrompt.ContentLimitPromptText + new string('字', 200);

            Assert.Equal(text, CharLimits.TruncateToolResult(text, 0));
            Assert.Equal(text, CharLimits.TruncateToolResult(text, -1));
        }
    }
}
