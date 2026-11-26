# Win With Words — Phase 1 Client Approval & Technical Access Checklist

> Use this checklist to obtain required Skillz access, confirm engine/SDK compatibility, and lock the open decisions in **Developer Specification Section 28** before finalizing the production networking architecture and Phase 2 art production.

---

## A. Required Technical Access & SDK Checks (Immediate Blockers for 2-Device Sandbox POC)

- [ ] **Skillz Developer Console Role-Based Access:** Developer invited to the client's Skillz organization (no personal developer accounts).
- [ ] **Skillz Game ID (Sandbox):** Confirmed Game ID created for **Win With Words**.
- [ ] **Real-Time Gameplay Format Enabled:** Confirm the Skillz Console game is configured for **Real-Time (Synchronous)** matches (not asynchronous Play & Compare).
- [ ] **Exact Skillz Unity SDK Package & Unity Version:** Download latest `sdk_unity_<VERSION>.unitypackage` from Skillz Console and confirm its officially supported Unity LTS version (workspace is currently Unity `6000.0.73f1`; public Skillz docs list Unity `2021.3 LTS` / `2022.3 LTS`).
- [ ] **Real-Time Hosting / Networking Option Enabled in Console:** Confirm whether Skillz Console is set up for:
  - [ ] Skillz Sync Server SDK (Skillz-hosted Linux Docker container)
  - [ ] Custom Authoritative Game Server (Linux Docker container)
  - [ ] Photon PUN (note: client-relayed security limitations must be acknowledged if chosen)
- [ ] **Apple Developer Organization Account Status:** Confirm timeline (not blocking Phase 1 Android POC, required before iOS TestFlight / App Store submission).

---

## B. Section 28 Open Design & Rules Approvals (Client Sign-Off Needed)

Please confirm whether the proposed specification defaults are approved or specify adjustments:

1. **Screen Orientation:** Portrait mode? *(Proposed: Yes — Portrait)*
2. **Question Timer:** 10 seconds per question (80s total answering time across 8 questions)? *(Proposed: 10s, configurable)*
3. **Early Question Transition:** If both players lock in their answers before 10 seconds expire, should the round end early (after ~0.5–1s) or wait the full 10 seconds? *(Proposed default in code: wait full timer unless approved)*
4. **Initial Question Bank:** 100 original verified English questions across Vocabulary, Synonyms/Antonyms, Spelling, and Grammar (Easy/Medium/Hard). Approve count and confirm desired category/difficulty ratio (e.g., 25 per category)?
5. **Scoring & Rounding Formula:** `1,000` points per correct answer + up to `100` speed-bonus points (wrong/unanswered/late = `0`, max = `8,800`), rounded down (`Floor`) from authoritative server remaining ms?
6. **Tie Handling:** If both players finish with equal scores, should the match end in a Skillz-supported neutral Tie (neutral plane outcome) OR use a deterministic secondary tiebreaker (e.g., faster cumulative answer time)? *(Random winner is strictly prohibited.)*
7. **Disconnect / Reconnect Grace Window:** Confirm reconnect grace window duration (e.g., 15 seconds while match timer continues without pausing) and Skillz-approved forfeit/abort behavior on timeout or opponent no-show.
8. **Plane Animation & Visual Theme:** Approve clean aviation-inspired 2D theme and 3–5 second non-graphic arcade plane shootdown on Results screen only (mockups to be delivered in Phase 2).
