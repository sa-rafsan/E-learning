import json
import math
import re
import sys
from collections import Counter
from difflib import SequenceMatcher

# Training corpus for TF-IDF + character n-gram cosine similarity
INTENT_EXAMPLES = {
    "greeting": [
        "hi", "hello", "hey", "hey there", "good morning", "good afternoon",
        "good evening", "assalamu alaikum", "who are you", "how are you", "kemon achen"
    ],
    "my_profile": [
        "what is my email", "what is my student id", "my student id", "my email address",
        "show my profile", "who am i", "amar email ki", "amar student id koto",
        "what is my batch and section", "my phone number"
    ],
    "search_lookup": [
        "what is the email of", "give me student id of", "find student email",
        "find teacher email", "who is student", "search student by name",
        "what is student id", "email address of", "phone number of", "find teacher",
        "who teaches", "details of student", "student 001 email", "student 001 id"
    ],
    "platform_stats": [
        "how many students currently in this platform", "how many students in batch 70 section b",
        "total students", "total teachers", "how many teachers do we have",
        "how many courses are there", "how many batches and sections",
        "students in batch 70", "count students in section a", "platform statistics",
        "koto jon student ache", "active and inactive students", "list all batches"
    ],
    "my_courses": [
        "show my courses", "what courses am i enrolled in", "which subjects do i have",
        "list my assigned courses", "my enrolled courses", "which courses do i teach",
        "amar course gula ki ki", "kon kon course ache", "course materials and syllabus"
    ],
    "class_schedule": [
        "what is my class schedule", "when is my next class", "show today routine",
        "do i have any class today", "weekly timetable by batch and section",
        "what time does class start and room", "ajke ki ki class ache",
        "amar routine dakhao", "tomorrow class schedule", "full week routine"
    ],
    "attendance": [
        "what is my attendance percentage", "how many classes have i attended",
        "how many times was i absent or late", "am i eligible for the exam",
        "70 percent attendance rule", "check my attendance record",
        "amar attendance koto percent", "present absent count"
    ],
    "assignments_quizzes": [
        "do i have any pending assignments", "upcoming quiz and exam deadlines",
        "show my quiz marks and grades", "my exam results and scores",
        "active quizzes or exams this week", "submission deadline kobe",
        "kon kon quiz ba assignment baki ache"
    ],
    "notifications": [
        "do i have any unread notifications", "my current notification",
        "show my recent alerts and announcements", "check class reminders",
        "notun kono notification asche ki", "unread alerts count"
    ],
    "messages_support": [
        "how can i message my teacher", "chat with classmate",
        "contact platform support", "open my inbox messages", "unread messages"
    ],
    "profile_password": [
        "how do i change my password", "update my profile photo",
        "edit account settings", "password change korbo kivabe", "reset my password"
    ],
    "admin_how_to": [
        "how do i create a new batch or section", "how to add a class schedule",
        "how to enroll students into a course", "how to add a new teacher or student",
        "kivabe batch ba routine add korbo"
    ],
    "thanks_bye": [
        "thank you", "thanks a lot", "bye", "goodbye", "dhonnobad"
    ]
}

STOP_WORDS = {
    "what", "is", "the", "are", "who", "teaches", "find", "search", "for", "show",
    "give", "me", "tell", "about", "details", "of", "email", "mail", "address",
    "student", "students", "teacher", "teachers", "course", "courses", "id",
    "number", "phone", "mobile", "please", "can", "you", "get", "ki", "koto",
    "er", "ar", "name", "in", "on", "at", "to", "a", "an", "my", "amar", "currently",
    "have", "this", "platform", "platfrom", "how", "many", "total", "count", "batch",
    "section", "sec", "do", "does", "did", "i", "am"
}

KNOWN_VOCAB = {
    "student", "students", "teacher", "teachers", "course", "courses", "batch",
    "section", "schedule", "routine", "timetable", "attendance", "absent", "present",
    "notification", "notifications", "assignment", "assignments", "quiz", "quizzes",
    "exam", "grades", "marks", "email", "password", "profile", "platform", "message"
}


def char_ngrams(text: str, n: int = 3) -> list[str]:
    clean = re.sub(r"[^a-z0-9\s]", " ", text.lower()).strip()
    words = clean.split()
    tokens = list(words)
    # Add word bigrams
    for i in range(len(words) - 1):
        tokens.append(f"{words[i]}_{words[i+1]}")
    # Add char 3-grams for typo resilience
    padded = f" {clean} "
    for i in range(max(0, len(padded) - n + 1)):
        tokens.append(padded[i:i+n])
    return tokens


def build_tfidf_index():
    docs = []
    df = Counter()
    for intent, phrases in INTENT_EXAMPLES.items():
        for phrase in phrases:
            tf = Counter(char_ngrams(phrase))
            docs.append((intent, tf))
            for tok in tf.keys():
                df[tok] += 1
    total_docs = len(docs)
    idf = {tok: math.log((1 + total_docs) / (1 + freq)) + 1.0 for tok, freq in df.items()}

    vectors = []
    for intent, tf in docs:
        vec = {tok: count * idf[tok] for tok, count in tf.items()}
        norm = math.sqrt(sum(v * v for v in vec.values())) or 1.0
        vectors.append((intent, {k: v / norm for k, v in vec.items()}))
    return idf, vectors


IDF, DOC_VECTORS = build_tfidf_index()


def correct_typos(words: list[str]) -> list[str]:
    corrected = []
    for w in words:
        if w in KNOWN_VOCAB or len(w) < 4:
            corrected.append(w)
            continue
        best_word = w
        best_ratio = 0.0
        for vocab in KNOWN_VOCAB:
            r = SequenceMatcher(None, w, vocab).ratio()
            if r > best_ratio:
                best_ratio = r
                best_word = vocab
        corrected.append(best_word if best_ratio >= 0.78 else w)
    return corrected


def analyze_question(question: str) -> dict:
    raw = (question or "").strip()
    lower = raw.lower()
    raw_words = re.findall(r"[a-z0-9\-]+", lower)
    norm_words = correct_typos(raw_words)
    norm_text = " ".join(norm_words)

    # TF-IDF cosine similarity against all intent examples
    q_tf = Counter(char_ngrams(norm_text))
    q_vec = {tok: cnt * IDF[tok] for tok, cnt in q_tf.items() if tok in IDF}
    q_norm = math.sqrt(sum(v * v for v in q_vec.values())) or 1.0
    q_vec = {k: v / q_norm for k, v in q_vec.items()}

    intent_scores = Counter()
    for intent, d_vec in DOC_VECTORS:
        sim = sum(val * d_vec[tok] for tok, val in q_vec.items() if tok in d_vec)
        if sim > intent_scores[intent]:
            intent_scores[intent] = sim

    ranked = intent_scores.most_common(2)
    top_intent, top_score = ranked[0] if ranked else ("platform_help", 0.0)
    second_intent, second_score = ranked[1] if len(ranked) > 1 else (None, 0.0)

    # Slot / entity extraction
    batch_m = re.search(r"\bbatch\s*[:\-]?\s*([a-z0-9\-]+)", norm_text)
    section_m = re.search(r"\b(?:section|sec)\s*[:\-]?\s*([a-z0-9]+)", norm_text)
    batch_term = batch_m.group(1) if batch_m else None
    section_term = section_m.group(1) if section_m else None

    asks_count = any(k in norm_text for k in ("how many", "total", "count", "koto"))
    asks_email = "email" in norm_words or "mail" in norm_words
    asks_student_id = ("student" in norm_words and "id" in norm_words) or "studentid" in norm_words or ("id" in norm_words and "my" in norm_words)
    asks_phone = "phone" in norm_words or "mobile" in norm_words
    asks_teacher = any(w in norm_words for w in ("teacher", "teachers", "instructor", "faculty", "teaches"))
    asks_schedule = any(w in norm_words for w in ("schedule", "routine", "timetable", "room", "today", "tomorrow"))
    asks_own = any(w in raw_words for w in ("my", "amar")) or "who am i" in norm_text

    search_terms = [w for w in raw_words if len(w) >= 2 and w not in STOP_WORDS]

    return {
        "normalized": norm_text,
        "intent": top_intent,
        "confidence": round(float(top_score), 4),
        "secondIntent": second_intent,
        "secondConfidence": round(float(second_score), 4),
        "batchTerm": batch_term,
        "sectionTerm": section_term,
        "searchTerms": search_terms,
        "asksCount": asks_count,
        "asksEmail": asks_email,
        "asksStudentId": asks_student_id,
        "asksPhone": asks_phone,
        "asksTeacher": asks_teacher,
        "asksSchedule": asks_schedule,
        "asksOwnInfo": asks_own
    }


def main():
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        try:
            payload = json.loads(line)
            res = analyze_question(payload.get("question", ""))
            sys.stdout.write(json.dumps(res) + "\n")
            sys.stdout.flush()
        except Exception as ex:
            sys.stdout.write(json.dumps({"error": str(ex)}) + "\n")
            sys.stdout.flush()


if __name__ == "__main__":
    main()

