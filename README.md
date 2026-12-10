GHOST PAPERS — Exam Paper Manager & Leak Tracker

A full-stack, zero-dependency, version-controlled examination paper management and leak forensics platform modeled on a GitHub-like workflow. GHOST PAPERS prevents examination paper leaks through cryptographic sealing, multi-trustee threshold release governance, compact offline capsules, and evidence-based leak attribution.

Key Features

Cryptographic Sealing & Watermarking: Seals examination papers with cryptographic hashing and watermarking (backend/CryptoEngine.cs) to protect integrity and trace distribution.

Threshold Release Governance: Enforces a multi-trustee approval workflow requiring a 3-of-5 trustee quorum (js/trustee.js, backend/PaperEngine.cs) before papers can be unlocked and released.

Offline Capsules & Leak Forensics: Packages compact offline capsules and supports evidence-based leak attribution (backend/ForensicsEngine.cs, js/forensics.js).

Pre-Seeded Question Bank & Exam Centers: Includes 3,000 pre-seeded questions across 40 setters (75 questions each in backend/QuestionSeeder.cs) and 500 exam centers (backend/DataStore.cs) for immediate testing and simulation.

Role-Based Dashboards: Dedicated interfaces for Organisers (js/organiser.js), Setters (js/setter.js), Trustees (js/trustee.js), Database Admins (js/dbadmin.js), Students (js/student.js), and Forensics (js/forensics.js).

Zero External Dependencies: Runs without package.json, requirements.txt, or external CDN libraries, and supports both local execution and static GitHub Pages deployment (js/ghpages-engine.js).

Tech Stack

Layer

Technology

Details

Backend

C# (.NET Framework 4.8) & PowerShell

server.ps1 compiles backend/*.cs at launch via Add-Type and serves a multi-threaded TcpListener HTTP/1.1 REST API (HttpServer.cs)

Persistence

JSON

File-based state storage in data/ghostpapers_state.json

Frontend

HTML5, CSS3, Vanilla JavaScript

9 modular scripts in js/ loaded directly in index.html

Static Hosting

GitHub Pages

Powered by js/ghpages-engine.js and .nojekyll

Project Structure

vertechx/
├── backend/
│   ├── CryptoEngine.cs       # Cryptographic sealing, hashing, and watermarking
│   ├── DataStore.cs          # State persistence and 500 pre-seeded exam centers
│   ├── ForensicsEngine.cs    # Leak attribution and forensics analysis
│   ├── HttpServer.cs         # Multi-threaded HTTP/1.1 REST API & static server
│   ├── Models.cs             # Core data models
│   ├── PaperEngine.cs        # Paper lifecycle and threshold release logic
│   └── QuestionSeeder.cs     # Seeds 3,000 questions (40 setters × 75 questions)
├── data/
│   └── ghostpapers_state.json
├── js/
│   ├── api.js                # Frontend API client
│   ├── app.js                # Application entry point and routing
│   ├── dbadmin.js            # Database admin view
│   ├── forensics.js          # Leak forensics view
│   ├── ghpages-engine.js     # Client-side engine for GitHub Pages static mode
│   ├── organiser.js          # Organiser dashboard
│   ├── setter.js             # Question setter dashboard
│   ├── student.js            # Student view
│   └── trustee.js            # Trustee quorum approval view
├── .nojekyll                 # Enables direct static serving on GitHub Pages
├── index.html                # Frontend entry point
├── logo.svg                  # Project logo
├── README.md                 # Project documentation
├── run_tests.ps1             # Integration test suite
├── server.ps1                # Local server launcher (default port 8787)
└── styles.css                # Application styles


Getting Started

Prerequisites

Windows PowerShell

.NET Framework 4.8 (uses built-in System.Web.Extensions, System.Net, and System.Core assemblies)

1. Clone the Repository

git clone https://github.com/team-void369/vertechx.git
cd vertechx


2. Start the Local Server

Run server.ps1 from the repository root:

powershell -ExecutionPolicy Bypass -File .\server.ps1


By default, the server listens on port 8787. You can specify a different port using the -Port parameter:

powershell -ExecutionPolicy Bypass -File .\server.ps1 -Port 9000


Once running, open your browser and navigate to http://localhost:8787.

Static Deployment (GitHub Pages)

The repository includes .nojekyll and js/ghpages-engine.js, allowing the frontend to run directly on GitHub Pages without starting the local PowerShell/.NET backend.

Running Tests

Execute the integration test suite (run_tests.ps1), which runs against an isolated temporary data_test_scratch directory:

powershell -ExecutionPolicy Bypass -File .\run_tests.ps1


Contributing

Fork the repository.

Create a feature branch (git checkout -b feature/your-feature).

Commit your changes (git commit -m "Add your feature").

Push to the branch (git push origin feature/your-feature).

Open a Pull Request.

License

[Specify your project license here, e.g., MIT]
  Then open `http://127.0.0.1:8787` in your browser.
