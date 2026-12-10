GHOST PAPERS — Exam Paper Manager & Leak Tracker
A full-stack, zero-dependency, version-controlled examination paper management and leak forensics platform modeled on a GitHub-like workflow. GHOST PAPERS prevents examination paper leaks through cryptographic sealing, multi-trustee threshold release governance, compact offline capsules, and evidence-based leak attribution.

## Architecture & Tech Stack
- **Backend (`backend/`)**: Modular C# (.NET Framework 4.8 compiled dynamically via `server.ps1` with zero external runtime dependencies) + multi-threaded `TcpListener` HTTP/1.1 REST API & static file server + JSON persistence (`data/ghostpapers_state.json`).
  - `Models.cs` — Core domain models (repositories, branches, commits, pull requests, setters, questions, centers, trustee shares, assignments, student receipts, forensic reports).
  - `CryptoEngine.cs` — SHA-256, HMAC-SHA256, GZip + AES-256-CBC + HMAC-SHA256 (Encrypt-then-MAC), GF(256) Shamir's Secret Sharing (`k=3, n=5`), and `<= 200 byte` compact Offline Release Capsule (`97 bytes` raw binary / `135 bytes` Base64Url `GPO1:...`).
  - `PaperEngine.cs` — Deterministic seeded paper-setting solver generating 500 distinct center papers (90 questions, 10 topics × 9, 1 mark each, balanced Easy/Medium/Hard, max `<= 6` questions per setter) with constraint-validation diagnostics.
  - `ForensicsEngine.cs` — Multi-layer leak attribution engine combining normalized fingerprinting, token/bigram/char-4-gram Jaccard matching, IDF rarity weighting, Kendall ordering correlation, HMAC assignment verification, collusion detection, and explicit uncertainty reporting.
  - `QuestionSeeder.cs` — Deterministic seeder creating 40 setters, 3,000 unique technical questions across 10 topics, and 500 centers (400 online / 100 offline).
  - `DataStore.cs` & `HttpServer.cs` — Thread-safe store, immutable hash-chained commit ledger, and RBAC REST API.
- **Frontend (root `/`)**: Responsive monochrome SPA (`index.html`, `styles.css`, `logo.svg`, `.nojekyll`, `js/api.js`, `js/ghpages-engine.js`, `js/organiser.js`, `js/dbadmin.js`, `js/forensics.js`, `js/setter.js`, `js/trustee.js`, `js/student.js`, `js/app.js`).

## Deploy to GitHub Pages
Because `index.html`, `styles.css`, `logo.svg`, `js/`, and `.nojekyll` live in the repository root with relative paths (`./`) and an automatic browser fallback engine (`js/ghpages-engine.js`), you can publish directly to GitHub Pages:
1. Push this repository to GitHub.
2. Open **Settings → Pages → Build and deployment → Deploy from a branch**, select branch **`main`** and folder **`/(root)`**, and click **Save**.
   - Static mode uses browser `localStorage` automatically on `*.github.io`, or pass `?api=https://your-server` to connect to a remote C# backend.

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
