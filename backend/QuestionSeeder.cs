using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace GhostPapers
{
    public static class QuestionSeeder
    {
        private static readonly string[] FirstNames = {
            "Aarav", "Ananya", "Vikram", "Priya", "Rohan", "Meera", "Karthik", "Divya", "Siddharth", "Neha",
            "Arjun", "Kavya", "Nikhil", "Sneha", "Rahul", "Ishita", "Aditya", "Pooja", "Varun", "Shreya",
            "Dev", "Riya", "Pranav", "Tanvi", "Kunal", "Aditi", "Manish", "Nandini", "Suresh", "Lakshmi",
            "Elena", "Marcus", "Lin", "Tariq", "Hannah", "Mateo", "Sora", "Claire", "Yusuf", "Nadia"
        };

        private static readonly string[] LastNames = {
            "Sharma", "Iyer", "Patel", "Nair", "Kulkarni", "Reddy", "Verma", "Menon", "Gupta", "Rao",
            "Desai", "Joshi", "Bose", "Kapoor", "Chatterjee", "Bhat", "Mehta", "Malhotra", "Srinivasan", "Banerjee",
            "Vance", "Chen", "Al-Mansoor", "Kowalski", "Okafor", "Lindqvist", "Morales", "Takahashi", "Dupont", "Haddad"
        };

        private static readonly string[] Institutions = {
            "IIT Bombay", "IIT Madras", "IISc Bengaluru", "IIIT Hyderabad", "NIT Trichy",
            "BITS Pilani", "ETH Zurich", "TU Munich", "NUS Singapore", "Imperial College",
            "CMU Security Lab", "Toronto Systems Group", "Oxford Computing", "Delft Distributed Lab", "KAIST CS"
        };

        private static readonly string[] Cities = {
            "Bengaluru", "Mumbai", "New Delhi", "Chennai", "Hyderabad", "Pune", "Kolkata", "Ahmedabad",
            "Jaipur", "Chandigarh", "Kochi", "Lucknow", "Bhopal", "Nagpur", "Indore", "Coimbatore",
            "Visakhapatnam", "Guwahati", "Bhubaneswar", "Thiruvananthapuram"
        };

        private static readonly string[] Regions = {
            "South Zone", "West Zone", "North Zone", "East Zone", "Central Zone"
        };

        private static readonly string[] CenterPrefixes = {
            "National Institute of Technology", "Central Examination Complex", "Regional Science Academy",
            "Metropolitan Engineering Campus", "State Polytechnic Center", "Institute of Advanced Computing",
            "Vanguard Technical University", "Civic Assessment Hall", "Frontier Digital Campus", "Heritage Engineering College"
        };

        // 10 topics x 10 distinct technical templates each (combined with unique scenario/parameters per question)
        private static readonly string[][] TopicConcepts = new string[][] {
            // 0: Cryptography & Network Security
            new string[] {
                "AES-GCM authentication tag verification with a {A}-bit nonce",
                "Shamir Secret Sharing over GF(256) with threshold k={A} and total shares n={B}",
                "HMAC-SHA256 Encrypt-then-MAC resistance against padding oracle attacks in block size {A}",
                "RSA-OAEP key encapsulation using modulus {A} bits and public exponent {B}",
                "Elliptic Curve Diffie-Hellman ephemeral key exchange on Curve25519 with {A} sessions",
                "Merkle tree inclusion proof verification for a ledger of {A} leaves",
                "HKDF-Extract and Expand key schedule deriving {A}-byte subkeys from shared entropy",
                "TLS 1.3 0-RTT replay protection window configured for {A} seconds",
                "Argon2id password hashing configured with {A} MiB memory cost and {B} lanes",
                "Ed25519 deterministic signature generation preventing nonce reuse across {A} messages"
            },
            // 1: Distributed Systems & Consensus
            new string[] {
                "Raft leader election split-vote mitigation with randomized timeouts between {A}ms and {B}ms",
                "PBFT Byzantine fault tolerance minimum replica count for tolerating f={A} faulty nodes",
                "Paxos prepare-promise quorum intersection across {A} acceptor nodes",
                "Lamport logical clock ordering across {A} concurrent microservices with {B} RPC hops",
                "Consistent hashing ring with {A} virtual nodes per physical shard during node churn",
                "Two-Phase Commit coordinator failure recovery across {A} participant shards",
                "Vector clock causal anomaly detection for {A} replicated storage partitions",
                "Dynamo-style sloppy quorum with R={A}, W={B}, and N=5 replication factor",
                "Gossip protocol epidemic dissemination convergence rounds across {A} cluster peers",
                "Linearizability vs sequential consistency under {A}ms network partition delay"
            },
            // 2: Algorithms & Complexity
            new string[] {
                "Dijkstra shortest path using a binary heap on a sparse graph with V={A} and E={B}",
                "Dynamic programming 0/1 knapsack memory optimization for capacity W={A} and {B} items",
                "KMP substring pattern matching prefix-table construction for pattern length {A}",
                "Red-Black tree worst-case height bound when storing {A} distinct keys",
                "Tarjan strongly connected components DFS traversal on {A} vertices and {B} edges",
                "Quickselect expected linear-time pivot partitioning on {A} unsorted elements",
                "Floyd-Warshall all-pairs shortest path negative-cycle detection on {A} vertices",
                "Bloom filter false-positive probability with m={A} bits and k={B} hash functions",
                "Amortized potential analysis of a dynamic array doubling from {A} to {B} slots",
                "Topological sort Kahn's algorithm in-degree queue over a DAG of {A} tasks"
            },
            // 3: Database Internals & SQL
            new string[] {
                "B+ Tree leaf-node fanout calculation with {A}-byte page size and {B}-byte keys",
                "MVCC snapshot isolation write-skew anomaly between {A} concurrent transactions",
                "Write-Ahead Logging ARIES recovery redo-undo pass after crash at LSN {A}",
                "LSM-Tree leveled compaction write amplification across {A} levels with ratio {B}",
                "Hash join memory partitioning with {A} buffers and inner relation of {B} pages",
                "Serializable two-phase locking deadlock detection wait-for graph of {A} txns",
                "Covering index index-only scan cost savings on a table with {A} million rows",
                "Query optimizer selectivity estimation for conjunctive predicates with {A}% and {B}% filters",
                "Strict 2PL vs Optimistic Concurrency Control abort rate under {A}% contention",
                "BCNF lossless-join and dependency-preserving decomposition for {A} attributes"
            },
            // 4: Operating Systems & Concurrency
            new string[] {
                "Multi-level page table virtual-to-physical TLB miss latency with {A}-level walk",
                "Reader-Writer lock writer starvation prevention under {A} concurrent reader threads",
                "CFS Linux scheduler virtual runtime fair share across {A} runnable tasks",
                "Copy-on-Write fork page fault overhead for a process holding {A} MB dirty pages",
                "Producer-Consumer bounded ring buffer condition variable signaling with {A} slots",
                "Deadlock Banker's algorithm safe-sequence verification across {A} resource types",
                "Compare-And-Swap lock-free stack ABA problem mitigation using {A}-bit version tags",
                "Page replacement Clock/Second-Chance hand sweep across {A} physical frames",
                "POSIX epoll edge-triggered non-blocking socket drain loop over {A} descriptors",
                "Priority inversion mitigation via priority inheritance across {A} mutex levels"
            },
            // 5: Computer Networks & Protocols
            new string[] {
                "TCP CUBIC congestion window growth after triple-duplicate ACK at cwnd={A} MSS",
                "BGP route-reflector AS-PATH loop prevention across {A} autonomous systems",
                "QUIC stream multiplexing head-of-line blocking elimination over {A} UDP streams",
                "DNSSEC chain of trust RRSIG validation from root zone down {A} delegations",
                "CIDR longest-prefix match trie lookup latency across {A}k BGP routes",
                "ARP cache poisoning mitigation using Dynamic ARP Inspection on {A} VLANs",
                "ICMP path MTU discovery black-hole fallback for {A}-byte tunnel encapsulation",
                "HTTP/2 HPACK dynamic header compression table eviction at {A} KB limit",
                "OSPF Dijkstra SPF area-border LSA flooding across {A} backbone routers",
                "Token bucket traffic shaper burst allowance with rate {A} Mbps and depth {B} KB"
            },
            // 6: Software Engineering & Testing
            new string[] {
                "Mutation testing mutant-kill score evaluation across {A} injected AST faults",
                "Property-based fuzzing shrinking minimal counterexample over {A} input bytes",
                "Cyclomatic complexity basis path count for a control-flow graph with {A} edges and {B} nodes",
                "Canary deployment automated rollback triggered at {A}% p99 latency regression",
                "Hexagonal architecture dependency inversion decoupling {A} domain ports",
                "Contract testing consumer-driven schema verification across {A} API versions",
                "Static taint analysis source-to-sink sanitization check across {A} call hops",
                "Semantic versioning breaking-change detection in a library exposing {A} endpoints",
                "Blue-green database migration expand-and-contract zero-downtime rollout for {A} tables",
                "Chaos engineering blast-radius containment limiting fault injection to {A}% pods"
            },
            // 7: Machine Learning & Statistics
            new string[] {
                "L2 Ridge regularization eigenvalue shrinkage on {A} collinear features with lambda={B}",
                "Gradient boosted decision tree learning rate shrinkage over {A} estimators",
                "ROC-AUC vs Precision-Recall AUC calibration under {A}% positive class imbalance",
                "Multi-head self-attention scaled dot-product variance normalization by sqrt({A})",
                "Bayesian posterior update with Beta({A}, {B}) conjugate prior after observed trials",
                "K-fold cross-validation data leakage prevention when fitting scaler across {A} folds",
                "Adam optimizer bias-corrected first and second moment estimates at step t={A}",
                "KL divergence asymmetry between true distribution P and variational Q over {A} states",
                "Principal Component Analysis explained variance ratio retention with {A} components",
                "Bootstrap confidence interval coverage accuracy using {A} resamples"
            },
            // 8: Cloud Architecture & DevOps
            new string[] {
                "Kubernetes Horizontal Pod Autoscaler stabilization window of {A}s at {B}% CPU target",
                "Circuit breaker half-open probe threshold after {A} consecutive upstream timeouts",
                "Multi-region active-active failover DNS TTL propagation bounded by {A} seconds",
                "Idempotency key deduplication ledger for distributed payment retries over {A} hours",
                "Container image SBOM attestation signing with Sigstore Cosign across {A} layers",
                "eBPF XDP packet drop rate limiting protecting ingress against {A} Mpps SYN flood",
                "Zero-trust SPIFFE workload identity mTLS short-lived certificate rotation every {A} min",
                "Outbox pattern transactional event relay guaranteeing at-least-once delivery for {A} msgs",
                "Terraform remote state locking conflict resolution across {A} concurrent pipelines",
                "Service mesh sidecar mTLS policy enforcement across {A} namespaces"
            },
            // 9: Discrete Mathematics & Logic
            new string[] {
                "Pigeonhole principle guaranteed collision bound when mapping {A} keys into {B} buckets",
                "Inclusion-Exclusion count of onto functions from {A} elements to {B} targets",
                "Euler totient phi(n) computation for RSA composite modulus n={A}*{B}",
                "Bipartite graph Hall's Marriage theorem matching condition across {A} left vertices",
                "First-order logic Skolemization and CNF conversion of a formula with {A} quantifiers",
                "Recurrence relation Master Theorem asymptotic tight bound for T(n)={A}T(n/{B})+n",
                "Planar graph Euler formula V - E + F = 2 edge bound for {A} vertices",
                "Modular multiplicative inverse via Extended Euclidean Algorithm mod {A}",
                "Chromatic number upper bound via Brooks' theorem for degree-{A} connected graph",
                "Finite-state DFA minimization via Myhill-Nerode equivalence classes over {A} states"
            }
        };

        private static readonly string[] QuestionFramings = {
            "During a production audit involving {CONCEPT}, which engineering property holds strictly true?",
            "When evaluating {CONCEPT} under adversarial load, what is the primary security or correctness guarantee?",
            "In a fault-tolerant architecture implementing {CONCEPT}, which failure mode or bound dominates?",
            "Consider a system configured for {CONCEPT}. Which design invariant prevents silent state corruption?",
            "An architect reviews {CONCEPT} prior to release. Which statement accurately characterizes its behavior?"
        };

        public static List<SetterProfile> CreateSetters(int count, int maxQuestionsPerSetter)
        {
            int n = Math.Max(1, Math.Min(200, count));
            int maxQ = Math.Max(1, maxQuestionsPerSetter);
            var list = new List<SetterProfile>(n);
            for (int i = 0; i < n; i++)
            {
                string id = string.Format("SET-{0:D2}", i + 1);
                string inst = Institutions[(i * 3) % Institutions.Length];
                string spec = PaperEngine.Topics[i % PaperEngine.Topics.Length];
                list.Add(new SetterProfile
                {
                    SetterId = id,
                    Name = "Setter " + (i + 1),
                    Institution = inst,
                    Specialty = spec,
                    MaxQuestions = maxQ,
                    PublicKeyFingerprint = CryptoEngine.Sha256Hex("setter-pubkey:" + id).Substring(0, 16).ToUpperInvariant()
                });
            }
            return list;
        }

        public static List<QuestionItem> CreateSeededQuestions(string repoId, string branch, List<SetterProfile> setters, int topicCount, int questionsPerSetter)
        {
            int tCount = Math.Max(1, Math.Min(PaperEngine.Topics.Length, topicCount));
            int qPerSetter = Math.Max(1, questionsPerSetter);
            var questions = new List<QuestionItem>(setters.Count * qPerSetter);
            string now = DateTime.UtcNow.AddDays(-2).ToString("o");
            int qCounter = 1;

            for (int sIdx = 0; sIdx < setters.Count; sIdx++)
            {
                string setterId = setters[sIdx].SetterId;
                int basePerTopic = qPerSetter / tCount;
                int rem = qPerSetter % tCount;
                int offset = (sIdx * Math.Max(1, rem)) % tCount;

                int qInSetter = 0;
                for (int tIdx = 0; tIdx < tCount; tIdx++)
                {
                    int shifted = (tIdx + offset) % tCount;
                    int countForTopic = basePerTopic + (shifted < rem ? 1 : 0);
                    string topic = PaperEngine.Topics[tIdx];

                    for (int k = 0; k < countForTopic; k++)
                    {
                        string diff = PaperEngine.Difficulties[qInSetter % 3];
                        int conceptIdx = (sIdx * 3 + tIdx * 5 + k) % 10;
                        int framingIdx = (sIdx + k + tIdx) % QuestionFramings.Length;

                        int paramA = 16 + ((sIdx * 13 + k * 7 + tIdx * 11) % 240);
                        int paramB = 3 + ((sIdx * 5 + k * 9 + tIdx * 3) % 29);

                        string concept = TopicConcepts[tIdx][conceptIdx]
                            .Replace("{A}", paramA.ToString())
                            .Replace("{B}", paramB.ToString());
                        string framing = QuestionFramings[framingIdx].Replace("{CONCEPT}", concept);

                        string qid = string.Format("Q-{0:D4}", qCounter);
                        string stem = string.Format("[{0}] {1} (Variant #{2}-{3})", topic.Split(' ')[0], framing, sIdx + 1, k + 1);

                        var opts = BuildOptions(tIdx, conceptIdx, diff, paramA, paramB, qCounter);
                        int correctIdx = qCounter % 4;
                        if (correctIdx != 0)
                        {
                            string tmp = opts[0];
                            opts[0] = opts[correctIdx];
                            opts[correctIdx] = tmp;
                        }

                        var item = new QuestionItem
                        {
                            QuestionId = qid,
                            RepoId = repoId,
                            Branch = branch,
                            SetterId = setterId,
                            Topic = topic,
                            Difficulty = diff,
                            Marks = 1,
                            Stem = stem,
                            Options = opts,
                            CorrectOptionIndex = correctIdx,
                            Explanation = "Verified by " + setterId + " under " + topic + " (" + diff + ") specification with parameter A=" + paramA + ".",
                            Version = 1,
                            IsRetired = false,
                            UpdatedAt = now
                        };
                        item.ContentHash = ComputeQuestionHash(item);
                        questions.Add(item);
                        qCounter++;
                        qInSetter++;
                    }
                }
            }
            return questions;
        }

        private static List<string> BuildOptions(int topicIdx, int conceptIdx, string diff, int a, int b, int seed)
        {
            string correct;
            string d1, d2, d3;
            switch (topicIdx)
            {
                case 0:
                    correct = "Maintains authenticated integrity and confidentiality bound to parameter " + a + " without key leakage";
                    d1 = "Allows unauthenticated ciphertext malleability whenever share count exceeds " + b;
                    d2 = "Reduces effective security margin below " + (b * 2) + " bits under chosen-plaintext queries";
                    d3 = "Requires broadcasting the master secret key prior to verification";
                    break;
                case 1:
                    correct = "Preserves quorum safety and causal ordering across " + a + " nodes via intersecting majorities";
                    d1 = "Guarantees zero message latency even during complete network partition";
                    d2 = "Allows conflicting leaders to commit divergent logs simultaneously";
                    d3 = "Eliminates the need for persistent write-ahead state across restarts";
                    break;
                case 2:
                    correct = "Achieves deterministic worst-case or expected bound bounded by input scale " + a + " and structure " + b;
                    d1 = "Degrades unconditionally to exponential time O(2^" + b + ") on sorted inputs";
                    d2 = "Requires Omega(" + a + "^3) auxiliary space regardless of pruning";
                    d3 = "Produces non-deterministic outputs unless randomized pivots are disabled";
                    break;
                case 3:
                    correct = "Guarantees durable ACID recovery and predictable I/O cost scaled to " + a + "-byte blocks";
                    d1 = "Exposes uncommitted dirty writes directly to concurrent snapshot readers";
                    d2 = "Bypassing write-ahead logging preserves durability after sudden power loss";
                    d3 = "Forces full table scans even when a covering B+ index matches the predicate";
                    break;
                case 4:
                    correct = "Prevents race conditions and priority hazards across " + a + " concurrent execution contexts";
                    d1 = "Permits deadlock cycles whenever lock acquisition order is randomized";
                    d2 = "Disables virtual memory isolation between kernel and user address spaces";
                    d3 = "Causes unbounded busy-wait spinlocks to outperform blocking futex queues";
                    break;
                case 5:
                    correct = "Maintains end-to-end congestion stability and loop-free routing across " + a + " hops";
                    d1 = "Drops all packets exceeding " + b + " bytes without signaling path MTU feedback";
                    d2 = "Disables sequence numbering to allow arbitrary out-of-order reassembly";
                    d3 = "Forces broadcast flooding across every autonomous system on each packet";
                    break;
                case 6:
                    correct = "Catches regressions early while isolating fault blast radius to " + b + "% of traffic";
                    d1 = "Increases cyclomatic coupling by embedding database drivers inside domain entities";
                    d2 = "Skips schema contract verification during backward-incompatible rollouts";
                    d3 = "Relies exclusively on manual post-release inspection instead of automated invariants";
                    break;
                case 7:
                    correct = "Stabilizes generalization and prevents target leakage across " + a + " evaluation partitions";
                    d1 = "Fits normalization statistics on the combined train-and-test matrix before splitting";
                    d2 = "Maximizes variance by removing regularization as feature collinearity grows";
                    d3 = "Treats accuracy on imbalanced " + a + "% classes as sufficient calibration proof";
                    break;
                case 8:
                    correct = "Enforces bounded failover, idempotent state transitions, and verified workload identity";
                    d1 = "Shares long-lived static root credentials in plaintext environment variables";
                    d2 = "Retries non-idempotent mutations infinitely without backoff or circuit breaking";
                    d3 = "Disables mutual TLS verification between internal mesh namespaces";
                    break;
                default:
                    correct = "Satisfies exact combinatorial or modular invariant derived from parameters " + a + " and " + b;
                    d1 = "Violates parity conservation whenever vertex degree equals " + b;
                    d2 = "Assumes modular inverses exist even when gcd(" + a + ", " + b + ") > 1";
                    d3 = "Collapses existential and universal quantifiers without Skolem dependencies";
                    break;
            }
            return new List<string> { correct, d1, d2, d3 };
        }

        public static string ComputeQuestionHash(QuestionItem q)
        {
            var ser = new JavaScriptSerializer();
            string canonical = q.QuestionId + "|" + q.SetterId + "|" + q.Topic + "|" + q.Difficulty + "|" + q.Marks + "|" +
                               q.Stem + "|" + ser.Serialize(q.Options ?? new List<string>()) + "|" + q.CorrectOptionIndex + "|" + q.IsRetired;
            return CryptoEngine.Sha256Hex(canonical);
        }

        public static List<ExamCenter> CreateCenters(int onlineCount, int offlineCount, string pinSeedPrefix)
        {
            int onN = Math.Max(0, onlineCount);
            int offN = Math.Max(0, offlineCount);
            int total = onN + offN;
            if (total <= 0) { onN = 1; total = 1; }
            string prefixKey = string.IsNullOrWhiteSpace(pinSeedPrefix) ? "center-pin:" : (pinSeedPrefix + ":pin:");

            var centers = new List<ExamCenter>(total);
            for (int i = 1; i <= total; i++)
            {
                string cid = string.Format("CTR-{0:D3}", i);
                bool isOffline = i > onN;
                string city = Cities[(i - 1) % Cities.Length];
                string region = Regions[(i - 1) % Regions.Length];
                string prefix = CenterPrefixes[(i * 3) % CenterPrefixes.Length];
                string name = prefix + " - " + city + (isOffline ? " [Offline Unit " + (i - onN) + "]" : " #" + i);
                string passcode = "PIN-" + CryptoEngine.Sha256Hex(prefixKey + cid).Substring(0, 6).ToUpperInvariant();

                var trustees = new List<TrusteeShareRecord>(5);
                for (int t = 1; t <= 5; t++)
                {
                    string fn = FirstNames[(i + t * 5) % FirstNames.Length];
                    string ln = LastNames[(i * 2 + t * 3) % LastNames.Length];
                    trustees.Add(new TrusteeShareRecord
                    {
                        TrusteeIndex = t,
                        TrusteeId = cid + "-T" + t,
                        TrusteeName = fn + " " + ln + " (Trustee " + t + ")",
                        ShareToken = null,
                        ShareHash = null,
                        Submitted = false,
                        SubmittedAt = null
                    });
                }

                centers.Add(new ExamCenter
                {
                    CenterId = cid,
                    CenterNumber = i,
                    Name = name,
                    City = city,
                    Region = region,
                    ConnectivityMode = isOffline ? "OFFLINE" : "ONLINE",
                    Capacity = 120 + ((i * 17) % 180),
                    CenterPasscode = passcode,
                    CenterPasscodeHash = CryptoEngine.Sha256Hex(cid + ":" + passcode),
                    Trustees = trustees,
                    LockStatus = "UNGENERATED",
                    SharesSubmittedCount = 0
                });
            }
            return centers;
        }
    }
}
