# GHOST PAPERS
### Secure Examination Paper Management & Leak Forensics Platform

<p align="center">
  A secure, transparent and reliable examination management system designed to prevent question paper leaks, ensure fair assessments and trace unauthorized disclosures.
</p>

---

## About the Project

**GHOST PAPERS** is a secure examination paper management platform developed for the **VertechX 14.0 – 24-Hour Hackathon**, under the problem statement **GHOST PAPER**.

Large-scale examinations face several security challenges, including question paper leaks, insider threats, unauthorized access, unequal paper distribution and unreliable network connectivity.

Traditional examination systems often distribute identical question papers across multiple examination centers. When a paper is leaked, identifying its original source becomes extremely difficult.

GHOST PAPERS addresses these challenges by introducing a centralized yet controlled examination ecosystem that combines cryptography, role-based access control, automated question paper generation, secure paper distribution and intelligent leak investigation.

The platform follows a GitHub-like workflow where examination papers and question repositories can be managed, versioned, reviewed and tracked.

**Our goal is simple:**

Make examinations more secure, fair, traceable and resilient.

---

## The Problem We Are Solving

The hackathon problem statement highlights several major challenges:

- **Question Paper Leaks:** Prevent unauthorized access and premature disclosure of examination papers.
- **Insider Threats:** Reduce the possibility of information leaks caused by individuals with authorized access.
- **Identical Question Papers:** Make it possible to identify the source of a leaked paper through distinct paper assignments.
- **Unreliable Connectivity:** Ensure examination centers can retrieve their assigned papers even when internet connectivity is unavailable.
- **Paper Manipulation:** Detect modifications, incomplete content and fabricated examination papers.
- **Uncertain Leak Attribution:** Investigate leaked material using evidence rather than relying on assumptions.

GHOST PAPERS brings these requirements together into one integrated platform.

---

## Key Features

### 1. Adaptive Question Paper Generation

Automatically generates distinct examination papers for different examination centers while maintaining consistent difficulty and topic distribution.

- Generates 500 unique examination papers.
- Uses 3,000 questions distributed across 10 topics.
- Maintains 90 questions per paper.
- Includes 9 questions from each topic.
- Balances Easy, Medium and Hard questions.
- Limits each setter's contribution to a maximum of 6 questions per paper.

This helps maintain fairness while reducing the impact of a single paper leak.

### 2. Secure Question Management

Provides a controlled environment for question paper setters.

- Individual setter accounts.
- Maximum of 75 questions per setter.
- Question classification by topic and difficulty.
- GitHub-inspired commits and pull requests.
- Review and approval workflow.
- Version-controlled question management.

Every important change can be tracked through the system's commit history.

### 3. Multi-Authority Paper Release

Examination papers are protected through a multi-authority release mechanism.

- Five release trustees participate in the authorization process.
- At least three trustee approvals are required.
- Valid examination center credentials are required.
- Paper access is controlled by a configured release window.
- Cryptographic secret sharing protects the release process.

This prevents a single individual from independently authorizing examination paper access.

### 4. Cryptographic Security

The platform uses multiple cryptographic mechanisms to protect examination data.

| Technology | Purpose |
|---|---|
| SHA-256 | Data integrity and hashing |
| HMAC-SHA256 | Message authentication and verification |
| AES-256-CBC | Encryption |
| GZip | Data compression |
| Shamir's Secret Sharing | Multi-party secret reconstruction |

The encryption implementation uses an Encrypt-then-MAC approach to provide confidentiality and integrity protection.

### 5. Offline Examination Paper Retrieval

Examination centers may experience network failures during the release process.

GHOST PAPERS supports offline retrieval through a compact Offline Release Capsule.

- Designed for restricted network environments.
- Uses cryptographic verification.
- Supports authorized offline examination centers.
- Keeps the release payload within the 200-byte requirement.

The implemented capsule is 135 bytes in Base64URL representation.

### 6. Intelligent Leak Forensics

One of the major features of GHOST PAPERS is its leak investigation system.

When leaked examination material is discovered, the system analyzes it against the original examination papers and available assignment records.

The investigation engine uses:

- Text normalization and fingerprinting.
- Token similarity analysis.
- Bigram and character n-gram matching.
- IDF-based rarity weighting.
- Question ordering correlation.
- Cryptographic assignment verification.
- Collusion detection.
- Explicit uncertainty reporting.

The system helps investigators identify possible sources of leaked content while communicating the confidence and limitations of the evidence.

### 7. Hash-Chained Version History

The platform maintains a version-controlled examination management workflow.

- Tracks repository changes.
- Maintains commits and pull requests.
- Records important modifications.
- Uses a hash-chained commit ledger.
- Supports accountability and retrospective integrity checks.

This makes unauthorized or retrospective changes easier to investigate.

---

## System Architecture

GHOST PAPERS consists of two main components:

### Backend

Built using C# and .NET Framework 4.8.

The backend handles:

- Authentication and authorization.
- Examination paper generation.
- Cryptographic operations.
- Trustee approval and release.
- Question management.
- Leak investigation.
- Data storage and API requests.

### Frontend

A browser-based Single Page Application (SPA).

The frontend provides separate interfaces for examination organisers, setters, trustees and students.

It communicates with the backend through REST API endpoints.

### Technology Stack

| Component | Technology |
|---|---|
| Backend Language | C# |
| Backend Framework | .NET Framework 4.8 |
| Frontend | HTML5, CSS3, JavaScript |
| Communication | HTTP/1.1 REST API |
| Data Storage | JSON |
| Cryptography | SHA-256, HMAC-SHA256, AES-256-CBC |
| Secret Sharing | Shamir's Secret Sharing |
| Server | PowerShell-hosted C# HTTP server |
| Testing | PowerShell automated test suite |

---

## User Roles

The platform provides four separate role-based portals.

### 1. Examination Organiser

The organiser manages the overall examination process.

Responsibilities:

- Create and manage examination repositories.
- Configure examination release windows.
- Review and approve pull requests.
- Monitor the commit history.
- Manage examination centers.
- Generate examination papers.
- Access leak investigation reports.

### 2. Question Paper Setter

Setters are responsible for preparing examination questions.

Responsibilities:

- Add and manage questions.
- Assign topics and difficulty levels.
- Maintain their question bank.
- Commit changes.
- Submit pull requests for review.

Each setter can contribute up to 75 questions to the question bank.

### 3. Release Trustee

Trustees provide collective authorization before examination papers are released.

Responsibilities:

- Participate in the release approval process.
- Submit cryptographic shares.
- Verify examination center credentials.
- Authorize paper release during the permitted time window.
- Support offline paper retrieval.

At least 3 out of 5 trustees must approve the release.

### 4. Student

Students access their examination papers only after the required authorization is completed.

Responsibilities:

- Access the assigned examination paper.
- Complete the examination.
- Submit answers.
- Receive a cryptographically authenticated submission receipt.

---

## Examination Workflow

The general workflow of GHOST PAPERS is:

1. **Question Creation:** Setters prepare questions and organize them by topic and difficulty.
2. **Version Control:** Question changes are committed and submitted for review.
3. **Paper Generation:** The system generates distinct, difficulty-balanced examination papers for different centers.
4. **Secure Assignment:** Each examination center receives its assigned paper.
5. **Release Authorization:** Trustees collectively approve the release using the required cryptographic shares and center credentials.
6. **Paper Access:** Authorized students receive access to their examination papers.
7. **Submission:** Students complete their examinations and receive authenticated submission receipts.
8. **Leak Investigation:** If leaked content is discovered, the forensic engine analyzes it and generates an evidence-based attribution report.

---

## Problem Statement Requirements

The project is designed around the following fixed conditions provided in the VertechX 14.0 problem statement.

| Requirement | Specification |
|---|---:|
| Examination Centers | 500 |
| Offline Centers | 20% (100 centers) |
| Online Centers | 80% (400 centers) |
| Total Questions | 3,000 |
| Topics | 10 |
| Question Paper Setters | 40 |
| Questions per Setter | 75 |
| Questions per Paper | 90 |
| Questions per Topic | 9 |
| Marks per Question | 1 |
| Maximum Questions per Setter per Paper | 6 |
| Release Trustees | 5 |
| Required Trustee Approvals | 3 out of 5 |
| Maximum Offline Payload | 200 bytes |

The system aims to satisfy these constraints through automated paper generation, cryptographic access control and offline retrieval mechanisms.

---

## Project Structure

The repository is organized into backend logic, frontend resources, persistent data and supporting scripts.

```text
vertechx/
│
├── backend/
│   ├── Models.cs
│   ├── CryptoEngine.cs
│   ├── PaperEngine.cs
│   ├── ForensicsEngine.cs
│   ├── QuestionSeeder.cs
│   ├── DataStore.cs
│   └── HttpServer.cs
│
├── data/
│   └── ghostpapers_state.json
│
├── public/
│   ├── index.html
│   ├── styles.css
│   └── js/
│       ├── api.js
│       ├── organiser.js
│       ├── forensics.js
│       ├── setter.js
│       ├── trustee.js
│       ├── student.js
│       └── app.js
│
├── run_tests.ps1
├── server.ps1
└── README.md
```

### Important Files

| File | Description |
|---|---|
| `Models.cs` | Defines the main system data models. |
| `CryptoEngine.cs` | Handles encryption, hashing, authentication and secret sharing. |
| `PaperEngine.cs` | Generates and validates examination papers. |
| `ForensicsEngine.cs` | Performs leaked paper analysis and source attribution. |
| `QuestionSeeder.cs` | Initializes examination questions, setters and centers. |
| `DataStore.cs` | Manages application data and persistence. |
| `HttpServer.cs` | Handles HTTP requests and API operations. |
| `index.html` | Main frontend entry point. |
| `api.js` | Handles frontend-backend communication. |
| `organiser.js` | Organiser portal functionality. |
| `setter.js` | Setter portal functionality. |
| `trustee.js` | Trustee portal functionality. |
| `student.js` | Student portal functionality. |
| `forensics.js` | Leak investigation interface. |
| `server.ps1` | Starts the application server. |
| `run_tests.ps1` | Runs automated verification tests. |

---

## Installation and Setup

Follow these steps to run GHOST PAPERS on your local machine.

### Prerequisites

Make sure you have:

- Windows operating system.
- Windows PowerShell.
- A modern web browser.
- .NET Framework 4.8 or compatible Windows components required by the application.

No separate Node.js installation or frontend package manager is required for the current setup.

### Step 1: Clone the Repository

Open PowerShell or your terminal and execute:

```bash
git clone https://github.com/team-void369/vertechx.git
```

### Step 2: Navigate to the Project

```bash
cd vertechx
```

### Step 3: Start the Application

Execute:

```powershell
powershell -ExecutionPolicy Bypass -File .\server.ps1 -Port 8787
```

### Step 4: Open the Website

Once the server starts, open your browser and visit:

```text
http://127.0.0.1:8787
```

The GHOST PAPERS application should now be accessible locally.

---

## Running Automated Tests

The project includes a PowerShell-based automated verification suite.

To execute the tests, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\run_tests.ps1
```

The test suite checks important application components, including cryptographic operations, examination paper generation, authorization workflows and leak investigation functionality.

---

## Security Considerations

Security is a core part of GHOST PAPERS.

The platform incorporates:

- Role-based access control.
- Multi-authority release authorization.
- Cryptographic encryption and authentication.
- Hash-based integrity verification.
- Version-controlled examination changes.
- Secure offline release verification.
- Evidence-based leak attribution.

**Important:** This repository is a hackathon implementation and demonstration. Its security mechanisms should not be considered independently certified or production-ready. A real examination deployment would require additional security audits, protected secret storage, trusted time infrastructure, operational controls and independent validation.

---

## Future Scope

GHOST PAPERS can be extended further with:

- Integration with institutional examination management systems.
- Hardware security modules for stronger key protection.
- Independent trusted time service integration.
- Secure SMS-based offline authorization.
- Advanced forensic analysis for mixed-source and fabricated leaks.
- Improved monitoring and audit dashboards.
- Stronger identity verification for examination participants.
- Production-grade deployment and scalability improvements.

---

## Project Objective

The main objective of GHOST PAPERS is to build an examination ecosystem where:

- Every examination paper is generated fairly.
- Every release requires proper authorization.
- Every examination center receives its assigned paper.
- Every important modification can be tracked.
- Every suspected leak can be investigated using evidence.

**GHOST PAPERS — Securing Examinations Through Cryptography, Accountability and Intelligent Forensics.**

---

## Hackathon Information

**Event:** VertechX 14.0  
**Hackathon:** ASTRA 2026 – 24-Hour Hackathon  
**Problem Statement:** GHOST PAPER  
**Domain:** Cybersecurity  
**Project:** GHOST PAPERS

---

## Repository

GitHub: https://github.com/team-void369/vertechx

---

*Built as a solution to the GHOST PAPER problem statement for VertechX 14.0.*
Open a Pull Request.

License

[Specify your project license here, e.g., MIT]
  Then open `http://127.0.0.1:8787` in your browser.
