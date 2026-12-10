using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GhostPapers
{
    public static class ForensicsEngine
    {
        private class IndexedQuestion
        {
            public QuestionItem Question;
            public string Normalized;
            public HashSet<uint> Tokens;
            public HashSet<uint> Bigrams;
            public HashSet<uint> Char4Grams;
        }

        private static uint Fnv1a(string s)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < s.Length; i++)
            {
                hash ^= (byte)s[i];
                hash *= 16777619u;
            }
            return hash;
        }

        private static string NormalizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string s = text.ToLowerInvariant();
            s = Regex.Replace(s, @"[^a-z0-9\s]", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        private static void ExtractFeatures(string normalized, out HashSet<uint> tokens, out HashSet<uint> bigrams, out HashSet<uint> char4)
        {
            tokens = new HashSet<uint>();
            bigrams = new HashSet<uint>();
            char4 = new HashSet<uint>();

            if (string.IsNullOrEmpty(normalized)) return;

            var words = normalized.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length >= 2) tokens.Add(Fnv1a(words[i]));
                if (i + 1 < words.Length) bigrams.Add(Fnv1a(words[i] + "_" + words[i + 1]));
            }

            string compact = normalized.Replace(" ", "");
            if (compact.Length < 4)
            {
                char4.Add(Fnv1a(compact));
            }
            else
            {
                for (int i = 0; i <= compact.Length - 4; i++)
                {
                    char4.Add(Fnv1a(compact.Substring(i, 4)));
                }
            }
        }

        private static double Jaccard(HashSet<uint> a, HashSet<uint> b)
        {
            if (a.Count == 0 || b.Count == 0) return 0.0;
            int inter = 0;
            if (a.Count <= b.Count)
            {
                foreach (uint x in a) if (b.Contains(x)) inter++;
            }
            else
            {
                foreach (uint x in b) if (a.Contains(x)) inter++;
            }
            int union = a.Count + b.Count - inter;
            return union > 0 ? (double)inter / union : 0.0;
        }

        public static List<string> ParseLeakedInput(string rawInput)
        {
            var items = new List<string>();
            if (string.IsNullOrWhiteSpace(rawInput)) return items;

            string trimmed = rawInput.Trim();
            // Try JSON array first
            if (trimmed.StartsWith("["))
            {
                try
                {
                    var ser = new JavaScriptSerializer();
                    var arr = ser.Deserialize<List<object>>(trimmed);
                    if (arr != null)
                    {
                        foreach (var obj in arr)
                        {
                            if (obj is string)
                            {
                                string st = ((string)obj).Trim();
                                if (st.Length > 8) items.Add(st);
                            }
                            else if (obj is Dictionary<string, object>)
                            {
                                var dict = (Dictionary<string, object>)obj;
                                object val;
                                if (dict.TryGetValue("stem", out val) || dict.TryGetValue("question", out val) || dict.TryGetValue("text", out val))
                                {
                                    string st = Convert.ToString(val).Trim();
                                    if (st.Length > 8) items.Add(st);
                                }
                            }
                        }
                        if (items.Count > 0) return items;
                    }
                }
                catch { }
            }

            // Parse line-by-line or numbered blocks while stripping A)/B)/C)/D) option lines
            var lines = trimmed.Replace("\r\n", "\n").Split('\n');
            var current = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line))
                {
                    if (current.Length > 0)
                    {
                        items.Add(CleanQuestionPrefix(current.ToString()));
                        current.Clear();
                    }
                    continue;
                }

                // Skip standalone option lines like "A) ..." or "B. ..."
                if (Regex.IsMatch(line, @"^[A-Da-d][\)\.\:]\s+"))
                {
                    continue;
                }

                // New numbered question starts a new item
                if (Regex.IsMatch(line, @"^(Q?\d+[\.\)\:]|\[Q-\d+\]|\-\s+Q?\d+)") && current.Length > 0)
                {
                    items.Add(CleanQuestionPrefix(current.ToString()));
                    current.Clear();
                }

                if (current.Length > 0) current.Append(" ");
                current.Append(line);
            }

            if (current.Length > 0)
            {
                items.Add(CleanQuestionPrefix(current.ToString()));
            }

            return items.Where(x => !string.IsNullOrWhiteSpace(x) && x.Length >= 8).ToList();
        }

        private static string CleanQuestionPrefix(string raw)
        {
            string s = raw.Trim();
            s = Regex.Replace(s, @"^(\[Q-\d+\]\s*|Q?\d+[\.\)\:]\s*)", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s*\(\d+\s*marks?\)\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s*\[(Easy|Medium|Hard)\]\s*$", "", RegexOptions.IgnoreCase);
            return s.Trim();
        }

        public static LeakAnalysisResult AnalyzeLeak(
            string repoId,
            string rawLeakText,
            List<QuestionItem> bankQuestions,
            List<ExamCenter> centers,
            Dictionary<string, CenterPaperAssignment> assignments)
        {
            var parsed = ParseLeakedInput(rawLeakText);
            var activeBank = bankQuestions.Where(q => !q.IsRetired).ToList();
            var questionLookup = new Dictionary<string, QuestionItem>();
            for (int i = 0; i < activeBank.Count; i++)
            {
                questionLookup[activeBank[i].QuestionId] = activeBank[i];
            }

            // Index bank questions
            var indexed = new List<IndexedQuestion>(activeBank.Count);
            for (int i = 0; i < activeBank.Count; i++)
            {
                string norm = NormalizeText(activeBank[i].Stem);
                HashSet<uint> t, b, c4;
                ExtractFeatures(norm, out t, out b, out c4);
                indexed.Add(new IndexedQuestion
                {
                    Question = activeBank[i],
                    Normalized = norm,
                    Tokens = t,
                    Bigrams = b,
                    Char4Grams = c4
                });
            }

            // Compute center frequency & position maps per QuestionId
            var qCenterCount = new Dictionary<string, int>();
            var centerPosMaps = new Dictionary<string, Dictionary<string, int>>();
            var centerAssignmentsList = new List<CenterPaperAssignment>();

            foreach (var c in centers)
            {
                CenterPaperAssignment a;
                if (!assignments.TryGetValue(c.CenterId, out a) || a.OrderedQuestionIds == null) continue;
                centerAssignmentsList.Add(a);
                var posMap = new Dictionary<string, int>();
                for (int p = 0; p < a.OrderedQuestionIds.Count; p++)
                {
                    string qid = a.OrderedQuestionIds[p];
                    posMap[qid] = p;
                    int prev = 0;
                    qCenterCount.TryGetValue(qid, out prev);
                    qCenterCount[qid] = prev + 1;
                }
                centerPosMaps[c.CenterId] = posMap;
            }

            int totalCenters = Math.Max(1, centerAssignmentsList.Count);
            var breakdown = new List<MatchedLeakItem>();
            int exactCount = 0, modCount = 0, fabCount = 0;

            // Track matched bank items with their input order and forensic IDF weight
            var matchedItems = new List<MatchedLeakItem>();

            for (int idx = 0; idx < parsed.Count; idx++)
            {
                string snippet = parsed[idx];
                string normIn = NormalizeText(snippet);
                HashSet<uint> inTok, inBi, inC4;
                ExtractFeatures(normIn, out inTok, out inBi, out inC4);

                IndexedQuestion bestMatch = null;
                double bestSim = 0.0;

                for (int j = 0; j < indexed.Count; j++)
                {
                    var cand = indexed[j];
                    if (normIn == cand.Normalized)
                    {
                        bestMatch = cand;
                        bestSim = 1.0;
                        break;
                    }
                    double sTok = Jaccard(inTok, cand.Tokens);
                    if (sTok < 0.15) continue; // fast prune
                    double sBi = Jaccard(inBi, cand.Bigrams);
                    double sC4 = Jaccard(inC4, cand.Char4Grams);
                    double sim = 0.40 * sTok + 0.35 * sBi + 0.25 * sC4;
                    if (sim > bestSim)
                    {
                        bestSim = sim;
                        bestMatch = cand;
                    }
                }

                string classification;
                if (bestMatch != null && bestSim >= 0.92)
                {
                    classification = "EXACT_BANK_MATCH";
                    exactCount++;
                }
                else if (bestMatch != null && bestSim >= 0.42)
                {
                    classification = "MODIFIED_MATCH";
                    modCount++;
                }
                else
                {
                    classification = "UNMATCHED_OR_FABRICATED";
                    fabCount++;
                }

                int freq = 0;
                double idf = 0.0;
                if (classification != "UNMATCHED_OR_FABRICATED" && bestMatch != null)
                {
                    qCenterCount.TryGetValue(bestMatch.Question.QuestionId, out freq);
                    idf = Math.Log((double)totalCenters / Math.Max(1, freq));
                }

                var item = new MatchedLeakItem
                {
                    InputIndex = idx + 1,
                    InputSnippet = snippet.Length > 160 ? snippet.Substring(0, 157) + "..." : snippet,
                    MatchClassification = classification,
                    MatchedQuestionId = (classification != "UNMATCHED_OR_FABRICATED" && bestMatch != null) ? bestMatch.Question.QuestionId : null,
                    MatchedTopic = (classification != "UNMATCHED_OR_FABRICATED" && bestMatch != null) ? bestMatch.Question.Topic : null,
                    MatchedSetterId = (classification != "UNMATCHED_OR_FABRICATED" && bestMatch != null) ? bestMatch.Question.SetterId : null,
                    OriginalStem = (classification != "UNMATCHED_OR_FABRICATED" && bestMatch != null) ? bestMatch.Question.Stem : null,
                    SimilarityScore = Math.Round(bestSim, 3),
                    CenterFrequency = freq,
                    ForensicWeight = Math.Round(idf * bestSim, 3)
                };
                breakdown.Add(item);
                if (classification != "UNMATCHED_OR_FABRICATED")
                {
                    matchedItems.Add(item);
                }
            }

            // Total theoretical IDF weight of all matched bank questions
            double totalMatchedIdf = matchedItems.Sum(m => Math.Max(0.25, m.ForensicWeight));
            var centerLookup = centers.ToDictionary(c => c.CenterId, c => c);

            var suspectList = new List<SuspectCenterResult>();
            for (int cIdx = 0; cIdx < centerAssignmentsList.Count; cIdx++)
            {
                var a = centerAssignmentsList[cIdx];
                var posMap = centerPosMaps[a.CenterId];

                var matchedForCenter = new List<MatchedLeakItem>();
                var matchedIdsSet = new HashSet<string>();
                double idfSum = 0.0;
                int cExact = 0, cMod = 0;

                // Track pairs of (leakIdx, paperPos) for ordering correlation
                var leakRanks = new List<double>();
                var paperPositions = new List<double>();

                for (int m = 0; m < matchedItems.Count; m++)
                {
                    var mi = matchedItems[m];
                    int paperPos;
                    if (mi.MatchedQuestionId != null && posMap.TryGetValue(mi.MatchedQuestionId, out paperPos))
                    {
                        if (!matchedIdsSet.Contains(mi.MatchedQuestionId))
                        {
                            matchedIdsSet.Add(mi.MatchedQuestionId);
                            matchedForCenter.Add(mi);
                            idfSum += Math.Max(0.25, mi.ForensicWeight);
                            if (mi.MatchClassification == "EXACT_BANK_MATCH") cExact++;
                            else cMod++;

                            leakRanks.Add(mi.InputIndex);
                            paperPositions.Add(paperPos);
                        }
                    }
                }

                if (matchedForCenter.Count == 0) continue;

                double coverage = matchedItems.Count > 0 ? (double)matchedForCenter.Count / matchedItems.Count : 0.0;
                double idfNorm = totalMatchedIdf > 0 ? (idfSum / totalMatchedIdf) : 0.0;
                double orderCorr = ComputeOrderCorrelation(leakRanks, paperPositions);

                // Penalize tiny coincidental 1-2 question overlaps (expected random overlap for 90/3000 is 3%)
                double sizeFactor = Math.Min(1.0, matchedForCenter.Count / Math.Max(5.0, Math.Min(15.0, matchedItems.Count * 0.7)));
                double orderBonus = (matchedForCenter.Count >= 4 && orderCorr > 0.5) ? (orderCorr * 8.0) : 0.0;
                double score = Math.Min(100.0, Math.Round((idfNorm * 75.0 + coverage * 20.0) * sizeFactor + orderBonus, 2));

                ExamCenter centerObj = centerLookup[a.CenterId];
                bool sigValid = PaperEngine.VerifyAssignmentSignature(a, questionLookup);

                string summary = string.Format("{0}/{1} bank-matched items ({2} exact, {3} modified); {4}% coverage",
                    matchedForCenter.Count, matchedItems.Count, cExact, cMod, Math.Round(coverage * 100, 1));
                if (matchedForCenter.Count >= 3)
                {
                    summary += string.Format("; order corr r={0}", Math.Round(orderCorr, 2));
                }

                suspectList.Add(new SuspectCenterResult
                {
                    CenterId = a.CenterId,
                    CenterName = centerObj.Name + " (" + centerObj.City + ")",
                    ConnectivityMode = centerObj.ConnectivityMode,
                    LockStatus = centerObj.LockStatus,
                    AttributionScore = score,
                    RawIdfScore = Math.Round(idfSum, 2),
                    ExactMatches = cExact,
                    ModifiedMatches = cMod,
                    TotalMatched = matchedForCenter.Count,
                    CoverageRatio = Math.Round(coverage, 3),
                    OrderingCorrelation = Math.Round(orderCorr, 3),
                    AssignmentSignatureValid = sigValid,
                    MatchedQuestionIds = matchedIdsSet.ToList(),
                    EvidenceSummary = summary
                });
            }

            suspectList = suspectList
                .OrderByDescending(s => s.AttributionScore)
                .ThenByDescending(s => s.TotalMatched)
                .ThenByDescending(s => s.OrderingCorrelation)
                .Take(10)
                .ToList();

            for (int i = 0; i < suspectList.Count; i++)
            {
                suspectList[i].Rank = i + 1;
            }

            // Collusion detection: check if top-1 explains < 75% of matched items and top-1 + another explains >= 85%
            bool collusionDetected = false;
            string collusionSummary = "No multi-center split-source collusion signature detected.";
            if (matchedItems.Count >= 8 && suspectList.Count >= 2 && suspectList[0].CoverageRatio < 0.78)
            {
                var topSet = new HashSet<string>(suspectList[0].MatchedQuestionIds);
                int bestCombined = topSet.Count;
                SuspectCenterResult bestPartner = null;
                for (int i = 1; i < suspectList.Count; i++)
                {
                    var union = new HashSet<string>(topSet);
                    foreach (var qid in suspectList[i].MatchedQuestionIds) union.Add(qid);
                    int gained = union.Count - topSet.Count;
                    if (gained >= 3 && union.Count > bestCombined)
                    {
                        bestCombined = union.Count;
                        bestPartner = suspectList[i];
                    }
                }
                double combinedCov = (double)bestCombined / matchedItems.Count;
                if (bestPartner != null && combinedCov >= 0.82)
                {
                    collusionDetected = true;
                    collusionSummary = string.Format(
                        "Potential multi-center collusion: {0} ({1} items) + {2} ({3} items) jointly cover {4}/{5} ({6}%) of bank-matched leaked questions.",
                        suspectList[0].CenterId, suspectList[0].TotalMatched,
                        bestPartner.CenterId, bestPartner.TotalMatched,
                        bestCombined, matchedItems.Count, Math.Round(combinedCov * 100, 1));
                }
            }

            // Explicit uncertainty & confidence calibration
            var notes = new List<string>();
            double fabRatio = parsed.Count > 0 ? (double)fabCount / parsed.Count : 1.0;
            if (fabCount > 0)
            {
                notes.Add(string.Format("{0} of {1} submitted items ({2}%) did not match the 3,000-question bank and may be fabricated, out-of-scope, or heavily rewritten.",
                    fabCount, parsed.Count, Math.Round(fabRatio * 100, 1)));
            }
            if (modCount > 0)
            {
                notes.Add(string.Format("{0} items matched via fuzzy n-gram similarity (modified/paraphrased text); attribution treats modified matches with reduced weight.", modCount));
            }
            if (matchedItems.Count < 8)
            {
                notes.Add(string.Format("Small sample size ({0} bank-matched items): multiple centers naturally share overlapping subsets from the 3,000-question pool.", matchedItems.Count));
            }
            if (suspectList.Count >= 2)
            {
                double gap = suspectList[0].AttributionScore - suspectList[1].AttributionScore;
                if (gap < 10.0 || Math.Abs(suspectList[0].TotalMatched - suspectList[1].TotalMatched) <= 1)
                {
                    notes.Add(string.Format("Close separation between rank #1 ({0}, score {1}) and rank #2 ({2}, score {3}); sole attribution would be premature.",
                        suspectList[0].CenterId, suspectList[0].AttributionScore, suspectList[1].CenterId, suspectList[1].AttributionScore));
                }
            }

            string confidence;
            string verdict;
            if (parsed.Count == 0 || matchedItems.Count < 3 || fabRatio >= 0.65)
            {
                confidence = "INSUFFICIENT_OR_FABRICATED";
                verdict = "Insufficient authentic bank matches to attribute leak reliably. High proportion of fabricated or unmatched content.";
            }
            else if (collusionDetected)
            {
                confidence = "MODERATE_COLLUSION";
                verdict = string.Format("Split-source leak signature across {0} and partner center; no single center explains the full set.", suspectList[0].CenterId);
            }
            else if (suspectList.Count == 0)
            {
                confidence = "INSUFFICIENT_OR_FABRICATED";
                verdict = "Matched questions do not appear in any generated center paper assignment.";
            }
            else if (suspectList[0].TotalMatched < 6 || (suspectList.Count >= 2 && (suspectList[0].AttributionScore - suspectList[1].AttributionScore) < 10.0))
            {
                confidence = "LOW_OR_AMBIGUOUS";
                verdict = string.Format("Ambiguous partial match: {0} leads with {1}/{2} matched items, but overlap with other centers prevents high-certainty attribution.",
                    suspectList[0].CenterId, suspectList[0].TotalMatched, matchedItems.Count);
            }
            else if (suspectList[0].TotalMatched >= 15 && suspectList[0].CoverageRatio >= 0.78 && fabRatio < 0.35 &&
                     (suspectList.Count == 1 || (suspectList[0].AttributionScore - suspectList[1].AttributionScore) >= 15.0))
            {
                confidence = "HIGH";
                verdict = string.Format("Strong attribution to {0} ({1}) explaining {2}/{3} bank-matched items with clear statistical separation.",
                    suspectList[0].CenterId, suspectList[0].CenterName, suspectList[0].TotalMatched, matchedItems.Count);
            }
            else
            {
                confidence = "MODERATE";
                verdict = string.Format("Probable source {0} ({1}), tempered by partial sample size, paraphrasing, or secondary center overlap.",
                    suspectList[0].CenterId, suspectList[0].CenterName);
            }

            return new LeakAnalysisResult
            {
                AnalysisId = "LKA-" + CryptoEngine.Sha256Hex(DateTime.UtcNow.Ticks + ":" + rawLeakText).Substring(0, 8).ToUpperInvariant(),
                RepoId = repoId,
                ParsedItemCount = parsed.Count,
                ExactMatchCount = exactCount,
                ModifiedMatchCount = modCount,
                FabricatedOrUnmatchedCount = fabCount,
                ConfidenceLevel = confidence,
                AttributionVerdict = verdict,
                MultiCenterCollusionDetected = collusionDetected,
                CollusionSummary = collusionSummary,
                UncertaintyNotes = notes,
                SuspectCenters = suspectList,
                ItemBreakdown = breakdown,
                AnalyzedAt = DateTime.UtcNow.ToString("o")
            };
        }

        private static double ComputeOrderCorrelation(List<double> x, List<double> y)
        {
            int n = x.Count;
            if (n < 3) return 0.0;
            // Kendall-like concordant/discordant pair correlation normalized to [-1, 1]
            int conc = 0, disc = 0;
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    double dx = x[j] - x[i];
                    double dy = y[j] - y[i];
                    if (dx * dy > 0) conc++;
                    else if (dx * dy < 0) disc++;
                }
            }
            int total = conc + disc;
            return total > 0 ? (double)(conc - disc) / total : 0.0;
        }
    }
}
