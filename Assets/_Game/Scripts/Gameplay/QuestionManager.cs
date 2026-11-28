using System;
using System.Collections.Generic;
using WinWithWords.Core;
using WinWithWords.Questions;

namespace WinWithWords.Gameplay
{
    /// <summary>
    /// Validates and selects an ordered, non-repeating set of match questions using QuestionValidator.
    /// Pure C# so both local simulation and future server selection share the same guarantees.
    /// </summary>
    public sealed class QuestionManager
    {
        private readonly List<QuestionRecord> _validatedQuestions = new List<QuestionRecord>();

        public string SchemaVersion { get; private set; }
        public string ContentVersion { get; private set; }
        public int AvailableQuestionCount => _validatedQuestions.Count;
        public QuestionValidationReport LastValidationReport { get; private set; }

        public bool LoadAndValidate(QuestionBankDocument document)
        {
            _validatedQuestions.Clear();
            LastValidationReport = QuestionValidator.ValidateDocument(document);
            if (!LastValidationReport.IsValid)
                return false;

            SchemaVersion = document.schemaVersion;
            ContentVersion = document.contentVersion;
            _validatedQuestions.AddRange(document.questions);
            return true;
        }

        /// <summary>
        /// Selects exactly <paramref name="count"/> unique questions with no repeats.
        /// Providing a deterministic seed ensures reproducible selection for testing and fair matching.
        /// </summary>
        public IReadOnlyList<QuestionRecord> SelectMatchQuestions(
            int count = MatchConfig.ConfirmedQuestionsPerMatch,
            int? deterministicSeed = null)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), "Question count must be positive.");

            if (_validatedQuestions.Count < count)
            {
                throw new InvalidOperationException(
                    $"Question bank has only {_validatedQuestions.Count} validated questions, but {count} are required.");
            }

            var pool = new List<QuestionRecord>(_validatedQuestions);
            var rng = deterministicSeed.HasValue ? new Random(deterministicSeed.Value) : new Random();

            // Fisher-Yates shuffle for fair, non-repeating selection
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int swapIdx = rng.Next(0, i + 1);
                QuestionRecord temp = pool[i];
                pool[i] = pool[swapIdx];
                pool[swapIdx] = temp;
            }

            var selected = new List<QuestionRecord>(count);
            for (int i = 0; i < count; i++)
            {
                selected.Add(pool[i]);
            }

            return selected;
        }
    }
}
