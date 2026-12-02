package com.winwithwords.sync

import com.google.gson.Gson
import groovy.transform.CompileStatic

import java.nio.charset.StandardCharsets

@CompileStatic
class QuestionBankDocument {
    String schemaVersion
    String contentVersion
    List<QuestionRecord> questions
}

@CompileStatic
class QuestionRecord {
    String id
    String category
    String difficulty
    String question
    String questionText
    List<String> options
    int correctAnswerIndex
    String explanation

    String getEffectiveQuestionText() {
        return (question != null && !question.trim().isEmpty()) ? question : questionText
    }
}

@CompileStatic
class QuestionBankLoader {
    private static final Gson GSON = new Gson()
    private static final String DEFAULT_RESOURCE = 'questions_sample_v1.json'

    static List<QuestionRecord> loadDefaultBank() {
        InputStream stream = QuestionBankLoader.classLoader.getResourceAsStream(DEFAULT_RESOURCE)
        if (stream == null) {
            throw new IllegalStateException("Server question bank resource '${DEFAULT_RESOURCE}' not found on classpath.")
        }
        stream.withCloseable { InputStream s ->
            String json = new String(s.readAllBytes(), StandardCharsets.UTF_8)
            return parseAndValidate(json)
        }
    }

    static List<QuestionRecord> parseAndValidate(String json) {
        if (json == null || json.trim().isEmpty()) {
            throw new IllegalArgumentException('Question bank JSON is empty.')
        }

        QuestionBankDocument doc = GSON.fromJson(json, QuestionBankDocument)
        if (doc == null || doc.questions == null || doc.questions.isEmpty()) {
            throw new IllegalArgumentException('Question bank contains no questions.')
        }

        Set<String> seenIds = new HashSet<>()
        Set<String> seenPrompts = new HashSet<>()
        List<QuestionRecord> validated = new ArrayList<>(doc.questions.size())

        for (QuestionRecord q : doc.questions) {
            if (q == null) continue
            if (q.id == null || q.id.trim().isEmpty()) {
                throw new IllegalArgumentException('Question record missing id.')
            }
            if (!seenIds.add(q.id.trim())) {
                throw new IllegalArgumentException("Duplicate question id: ${q.id}")
            }
            String prompt = q.effectiveQuestionText
            if (prompt == null || prompt.trim().isEmpty()) {
                throw new IllegalArgumentException("Question ${q.id} missing question text.")
            }
            String normPrompt = prompt.trim().toLowerCase(Locale.ROOT)
            if (!seenPrompts.add(normPrompt)) {
                throw new IllegalArgumentException("Duplicate question text detected for id ${q.id}.")
            }
            if (q.options == null || q.options.size() != 4) {
                throw new IllegalArgumentException("Question ${q.id} must have exactly 4 options.")
            }
            if (q.correctAnswerIndex < 0 || q.correctAnswerIndex >= 4) {
                throw new IllegalArgumentException("Question ${q.id} has out-of-range correctAnswerIndex: ${q.correctAnswerIndex}")
            }
            validated.add(q)
        }

        return validated
    }

    /**
     * Deterministically selects N unique questions using the match RNG so both players
     * receive identical question ordering and identical option ordering.
     */
    static List<QuestionRecord> selectMatchQuestions(List<QuestionRecord> bank, int count, Random rng) {
        if (bank == null || bank.size() < count) {
            throw new IllegalArgumentException("Question bank has ${bank?.size() ?: 0} questions, need at least ${count}.")
        }
        List<QuestionRecord> pool = new ArrayList<>(bank)
        Collections.shuffle(pool, rng != null ? rng : new Random(0L))
        return new ArrayList<>(pool.subList(0, count))
    }
}
