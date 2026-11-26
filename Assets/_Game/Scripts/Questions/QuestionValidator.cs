using System;
using System.Collections.Generic;
using WinWithWords.Core;

namespace WinWithWords.Questions
{
    public sealed class QuestionValidationIssue
    {
        public string QuestionId { get; }
        public int RecordIndex { get; }
        public string Message { get; }

        public QuestionValidationIssue(int recordIndex, string questionId, string message)
        {
            RecordIndex = recordIndex;
            QuestionId = string.IsNullOrEmpty(questionId) ? "<missing-id>" : questionId;
            Message = message;
        }

        public override string ToString()
        {
            return $"[Index {RecordIndex} | ID {QuestionId}] {Message}";
        }
    }

    public sealed class QuestionValidationReport
    {
        public IReadOnlyList<QuestionValidationIssue> Issues { get; }
        public bool IsValid => Issues.Count == 0;

        public QuestionValidationReport(IReadOnlyList<QuestionValidationIssue> issues)
        {
            Issues = issues ?? Array.Empty<QuestionValidationIssue>();
        }
    }

    /// <summary>
    /// Automated validator enforcing Section 06 database integrity rules:
    /// unique stable IDs, supported categories/difficulties, 4 unique non-empty options,
    /// valid single correctAnswerIndex, and no duplicate question prompts.
    /// </summary>
    public static class QuestionValidator
    {
        private static readonly HashSet<string> ValidCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Vocabulary",
            "Synonyms",
            "Antonyms",
            "Synonyms / Antonyms",
            "Spelling",
            "Grammar"
        };

        private static readonly HashSet<string> ValidDifficulties = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Easy",
            "Medium",
            "Hard"
        };

        public static QuestionValidationReport ValidateDocument(QuestionBankDocument document)
        {
            var issues = new List<QuestionValidationIssue>();

            if (document == null)
            {
                issues.Add(new QuestionValidationIssue(-1, null, "QuestionBankDocument is null."));
                return new QuestionValidationReport(issues);
            }

            if (string.IsNullOrWhiteSpace(document.schemaVersion))
                issues.Add(new QuestionValidationIssue(-1, null, "schemaVersion is required."));

            if (string.IsNullOrWhiteSpace(document.contentVersion))
                issues.Add(new QuestionValidationIssue(-1, null, "contentVersion is required."));

            if (document.questions == null || document.questions.Length == 0)
            {
                issues.Add(new QuestionValidationIssue(-1, null, "Question bank contains no questions."));
                return new QuestionValidationReport(issues);
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var seenPrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < document.questions.Length; i++)
            {
                QuestionRecord record = document.questions[i];
                if (record == null)
                {
                    issues.Add(new QuestionValidationIssue(i, null, "Question record is null."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(record.id))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, "Question ID is missing or whitespace."));
                }
                else if (!seenIds.Add(record.id.Trim()))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, $"Duplicate question ID '{record.id}'."));
                }

                if (string.IsNullOrWhiteSpace(record.category) || !ValidCategories.Contains(record.category.Trim()))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, $"Invalid or unsupported category '{record.category}'."));
                }

                if (string.IsNullOrWhiteSpace(record.difficulty) || !ValidDifficulties.Contains(record.difficulty.Trim()))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, $"Invalid difficulty '{record.difficulty}'. Expected Easy, Medium, or Hard."));
                }

                if (string.IsNullOrWhiteSpace(record.question))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, "Question text is empty."));
                }
                else if (!seenPrompts.Add(record.question.Trim()))
                {
                    issues.Add(new QuestionValidationIssue(i, record.id, "Duplicate question prompt detected."));
                }

                if (record.options == null || record.options.Length != MatchConfig.ConfirmedOptionsPerQuestion)
                {
                    int actual = record.options?.Length ?? 0;
                    issues.Add(new QuestionValidationIssue(
                        i,
                        record.id,
                        $"Expected exactly {MatchConfig.ConfirmedOptionsPerQuestion} options, found {actual}."));
                }
                else
                {
                    var seenOptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int optIdx = 0; optIdx < record.options.Length; optIdx++)
                    {
                        string option = record.options[optIdx];
                        if (string.IsNullOrWhiteSpace(option))
                        {
                            issues.Add(new QuestionValidationIssue(i, record.id, $"Option at index {optIdx} is empty."));
                        }
                        else if (!seenOptions.Add(option.Trim()))
                        {
                            issues.Add(new QuestionValidationIssue(i, record.id, $"Duplicate option text '{option}' within question."));
                        }
                    }

                    if (record.correctAnswerIndex < 0 || record.correctAnswerIndex >= record.options.Length)
                    {
                        issues.Add(new QuestionValidationIssue(
                            i,
                            record.id,
                            $"correctAnswerIndex {record.correctAnswerIndex} is out of range [0..{record.options.Length - 1}]."));
                    }
                }
            }

            return new QuestionValidationReport(issues);
        }
    }
}
