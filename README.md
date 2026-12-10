GHOST PAPERS — Exam Paper Manager & Leak Tracker
A full-stack, zero-dependency, version-controlled examination paper management and leak forensics platform modeled on a GitHub-like workflow. GHOST PAPERS prevents examination paper leaks through cryptographic sealing, multi-trustee threshold release governance, compact offline capsules, and evidence-based leak attribution.

Key Features

Cryptographic Sealing & Watermarking: Seals examination papers with cryptographic hashing and watermarking (backend/CryptoEngine.cs) to protect integrity and trace distribution.

Threshold Release Governance: Enforces a multi-trustee approval workflow requiring a 3-of-5 trustee quorum (js/trustee.js, backend/PaperEngine.cs) before papers can be unlocked and released.

Offline Capsules & Leak Forensics: Packages compact offline capsules and supports evidence-based leak attribution (backend/ForensicsEngine.cs, js/forensics.js).

Pre-Seeded Question Bank & Exam Centers: Includes 3,000 pre-seeded questions across 40 setters (75 questions each in backend/QuestionSeeder.cs) and 500 exam centers (backend/DataStore.cs) for immediate testing and simulation.

Role-Based Dashboards: Dedicated interfaces for Organisers (js/organiser.js), Setters (js/setter.js), Trustees (js/trustee.js), Database Admins (js/dbadmin.js), Students (js/student.js), and Forensics (js/forensics.js).

Zero External Dependencies: Runs without package.json, requirements.txt, or external CDN libraries, and supports both local execution and static GitHub Pages deployment (js/ghpages-engine.js).

## Four Role-Based Portals
1. **Exam Organisers** (`organiser` / `ghost-org-2026`): Create repositories, configure release windows, review PRs, inspect the hash-chained commit ledger, trigger the 500-center paper engine, manage 500 centers (400 online / 100 offline), and run Leak Forensics.
2. **Question Paper Setters** (`setter1` / `ghost-set-2026`, or quick-select any `SET-01`..`SET-40`): Manage up to 75 questions per setter (3,000 total across 10 topics), tag topic/difficulty (1 mark each), commit edits, and open Pull Requests.
3. **Release Trustees** (`trustee` / `ghost-trust-2026`, 5 per center): Submit at least 3 of 5 GF(256) Shamir shares + center passcode inside the active release window to unlock the paper; verify & unlock offline centers using the 135-byte (`<= 200 bytes`) Offline Release Capsule.
4. **Students** (`student1` / `ghost-stu-2026`): Blocked until `>= 3/5` trustees release their center; take the 90-question exam and receive an HMAC-signed cryptographic submission receipt.

## Running & Testing
- **Run Automated Verification Suite**:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\run_tests.ps1
  ```
- **Start Live Application Server**:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\server.ps1 -Port 8787
  ```
  Then open `http://127.0.0.1:8787` in your browser.
