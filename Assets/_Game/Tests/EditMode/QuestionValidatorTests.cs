using System.IO;
using NUnit.Framework;
using UnityEngine;
using WinWithWords.Questions;

namespace WinWithWords.Tests.EditMode
{
    public sealed class QuestionValidatorTests
    {
        [Test]
        public void Phase1SampleJsonBank_PassesValidationWithZeroIssues()
        {
            string jsonPath = Path.Combine(Application.dataPath, "_Game/Data/questions_sample_v1.json");
            Assert.IsTrue(File.Exists(jsonPath), $"Expected sample question bank at {jsonPath}");

            string rawJson = File.ReadAllText(jsonPath);
            QuestionBankDocument doc = JsonUtility.FromJson<QuestionBankDocument>(rawJson);
            QuestionValidationReport report = QuestionValidator.ValidateDocument(doc);

            Assert.IsTrue(report.IsValid, string.Join("\n", report.Issues));
            Assert.AreEqual(8, doc.questions.Length);
        }

        [Test]
        public void MalformedBank_DetectsDuplicateIdBadOptionCountAndOutOfRangeIndex()
        {
            var doc = new QuestionBankDocument
            {
                schemaVersion = "1.0.0",
                contentVersion = "0.0.1-test",
                questions = new[]
                {
                    new QuestionRecord
                    {
                        id = "Q001",
                        category = "Synonyms",
                        difficulty = "Easy",
                        question = "Which word is a synonym for Happy?",
                        options = new[] { "Angry", "Joyful", "Nervous", "Tired" },
                        correctAnswerIndex = 1
                    },
                    new QuestionRecord
                    {
                        id = "Q001", // Duplicate ID
                        category = "UnknownCat", // Bad category
                        difficulty = "Impossible", // Bad difficulty
                        question = "Which word is a synonym for Happy?", // Duplicate prompt
                        options = new[] { "One", "Two", "Three" }, // Wrong option count
                        correctAnswerIndex = 5 // Out of range
                    }
                }
            };

            QuestionValidationReport report = QuestionValidator.ValidateDocument(doc);
            Assert.IsFalse(report.IsValid);
            Assert.GreaterOrEqual(report.Issues.Count, 4);
        }

        [Test]
        public void ClientQuestionView_CopiesOptionsAndDoesNotExposeAnswerIndex()
        {
            var record = new QuestionRecord
            {
                id = "Q001",
                category = "Synonyms",
                difficulty = "Easy",
                question = "Which word is a synonym for Happy?",
                options = new[] { "Angry", "Joyful", "Nervous", "Tired" },
                correctAnswerIndex = 1
            };

            ClientQuestionView view = record.ToClientView(0);
            Assert.AreEqual("Q001", view.Id);
            Assert.AreEqual(4, view.Options.Count);
            Assert.IsNull(typeof(ClientQuestionView).GetProperty("CorrectAnswerIndex"));
            Assert.IsNull(typeof(ClientQuestionView).GetField("correctAnswerIndex"));
        }
    }
}
