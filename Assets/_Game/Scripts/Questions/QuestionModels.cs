using System;
using System.Collections.Generic;

namespace WinWithWords.Questions
{
    /// <summary>
    /// Authoring / authoritative-server question record matching Section 06 JSON schema.
    /// Must NOT be sent with correctAnswerIndex to competitive clients before the answer window closes.
    /// </summary>
    [Serializable]
    public sealed class QuestionRecord
    {
        public string id;
        public string category;
        public string difficulty;
        public string question;
        public string[] options;
        public int correctAnswerIndex;

        public ClientQuestionView ToClientView(int questionIndex)
        {
            string[] optionsCopy = options != null ? (string[])options.Clone() : Array.Empty<string>();
            return new ClientQuestionView(
                questionIndex,
                id,
                category,
                difficulty,
                question,
                optionsCopy);
        }
    }

    /// <summary>
    /// Runtime display model safe to send to competitive clients while a question is active.
    /// Structurally omits correctAnswerIndex so UI cannot inspect or leak the answer early.
    /// </summary>
    public sealed class ClientQuestionView
    {
        public int QuestionIndex { get; }
        public string Id { get; }
        public string Category { get; }
        public string Difficulty { get; }
        public string QuestionText { get; }
        public IReadOnlyList<string> Options { get; }

        public ClientQuestionView(
            int questionIndex,
            string id,
            string category,
            string difficulty,
            string questionText,
            IReadOnlyList<string> options)
        {
            QuestionIndex = questionIndex;
            Id = id;
            Category = category;
            Difficulty = difficulty;
            QuestionText = questionText;
            Options = options;
        }
    }

    /// <summary>
    /// Versioned JSON container for the expandable word trivia bank (Section 06).
    /// </summary>
    [Serializable]
    public sealed class QuestionBankDocument
    {
        public string schemaVersion;
        public string contentVersion;
        public QuestionRecord[] questions;
    }
}
