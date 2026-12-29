// Offline tests for the phrase source tables, the flight phase, the mouths and settings. Part of Tests.cs, run with tests/run.sh.
using System;
using System.Collections.Generic;
using Lonapse;

public static partial class Tests
{
    // ==== phrase source tables, flight phase, mouth math, new settings, body lines ====
    static class PhraseTableTests
    {
        // Minimum counts the finished table (about 1000 source rows) must reach.
        const int MinSeriousCalmRadio = 15;   // per serious phase: calm radio chatter rows tagged with the phase or "serious"
        const int MinCalmRows = 25;          // per calm phase: calm chatter rows tagged with the phase or "calm"
        const int MinPerCause = 8;            // rows per cause (any event, any band)
        const int MinSourceRows = 900;

        sealed class SrcRow
        {
            public string File, Loc;
            public Dictionary<string, string> F = new Dictionary<string, string>();
            public string this[string c] { get { string v; return F.TryGetValue(c, out v) ? v : ""; } }
        }

        static readonly string[] SrcColumns = { "clip_key", "event", "severity", "band", "role", "scene", "seq", "gender",
                                                "phase", "cause", "spanish", "english" };

        // Reads every *.tsv in dir (sorted, like build_lonapse.py), columns by header name. Problems go to errs.
        static List<SrcRow> ReadSources(string dir, List<string> errs, List<string> allLines)
        {
            List<SrcRow> rows = new List<SrcRow>();
            string[] files = System.IO.Directory.GetFiles(dir, "*.tsv");
            Array.Sort(files, string.CompareOrdinal);
            foreach (string path in files)
            {
                string name = System.IO.Path.GetFileName(path);
                string[] lines = System.IO.File.ReadAllLines(path, System.Text.Encoding.UTF8);
                allLines.AddRange(lines);
                string[] header = null;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
                    string[] f = line.Split('\t');
                    for (int k = 0; k < f.Length; k++) f[k] = f[k].Trim();
                    if (header == null)
                    {
                        header = f;
                        foreach (string c in SrcColumns)
                            if (Array.IndexOf(header, c) < 0) errs.Add(name + ": header lacks column " + c);
                        continue;
                    }
                    if (f.Length != header.Length) { errs.Add(name + ":" + (i + 1) + ": " + f.Length + " columns, header has " + header.Length); continue; }
                    SrcRow r = new SrcRow { File = name, Loc = name + ":" + (i + 1) };
                    for (int k = 0; k < f.Length; k++) r.F[header[k]] = f[k];
                    rows.Add(r);
                }
                if (header == null) errs.Add(name + ": no header line");
            }
            return rows;
        }

        static string Short(List<string> items, int max)
        {
            if (items.Count == 0) return "none";
            List<string> head = items.Count > max ? items.GetRange(0, max) : items;
            return string.Join(", ", head.ToArray()) + (items.Count > max ? " ... (" + items.Count + " in total)" : "");
        }

        static bool IsSeriousTag(string p) { return p == "serious" || Array.IndexOf(PhraseTable.SeriousPhases, p) >= 0; }

        static readonly System.Text.RegularExpressions.Regex FireEn = new System.Text.RegularExpressions.Regex(
            @"\b(fire|fires|flames?|smoke|smoking|burning)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // "llama" alone is also the verb "llamar" (Control llama), so only the plural and llamarada count as flame.
        // A flame line still has "flame" in its English text.
        static readonly System.Text.RegularExpressions.Regex FireEs = new System.Text.RegularExpressions.Regex(
            @"(fuego|humo|llamarada\w*|\bllamas\b)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex ExplodeEn = new System.Text.RegularExpressions.Regex(
            @"\bexplo(d|s)\w*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex ExplodeEs = new System.Text.RegularExpressions.Regex(
            @"(explot\w*|explosi\w*|estall\w*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly string[] FireOkEvents = { "staging", "throttle_full", "throttle_cut", "burn_soon", "countdown" };

        // Non-verbal panic lines (no cause needed): every word is an interjection or a stretched vowel.
        static readonly string[] Interjections = { "no", "ay", "ah", "oh", "uf", "uy", "eh", "mayday", "socorro", "ayuda",
                                                    "agarraos", "madre", "mía", "mia", "dios", "control", "vamos", "a", "ya", "sí", "si" };
        static bool NonVerbal(SrcRow r)
        {
            string[] words = System.Text.RegularExpressions.Regex.Split(r["spanish"].ToLowerInvariant(), @"[^\p{L}]+");
            int n = 0;
            foreach (string w in words)
            {
                if (w.Length == 0) continue;
                n++;
                bool stretched = System.Text.RegularExpressions.Regex.IsMatch(w, @"(\p{L})\1\1");
                if (!stretched && Array.IndexOf(Interjections, w) < 0) return false;
            }
            return n > 0;
        }

        public static void SourceTables(string dir)
        {
            if (!System.IO.Directory.Exists(dir)) { Console.WriteLine("SKIP  v3 tables: no folder " + dir); return; }
            List<string> readErr = new List<string>();
            List<string> all = new List<string>();
            List<SrcRow> rows = ReadSources(dir, readErr, all);
            Check(readErr.Count == 0 && rows.Count > 0, "v3 tables: every phrases/*.tsv has the 12 columns by name (" + rows.Count + " rows)", Short(readErr, 5));

            // the C# loader on the concatenated files (a later header line starts a new file)
            List<string> pe = new List<string>();
            PhraseTable t = PhraseTable.Parse(all, pe);
            Check(pe.Count == 0, "v3 tables: PhraseTable.Parse reads the concatenated files without errors (" + t.Count + " rows)", Short(pe, 5));
            Check(rows.Count >= MinSourceRows, "v3 tables: at least " + MinSourceRows + " source rows", rows.Count + " rows");
            {
                // In launch and ascent Mission Control never talked to the probe (every probe_chat row was calm)
                List<string> noChat = new List<string>();
                // the lines each stock core uses (a core without own lines yet borrows generic, ProbeCores.DefaultLines)
                var lineSets = new List<string>();
                foreach (string key in ProbeCores.Keys)
                    if (!lineSets.Contains(ProbeCores.DefaultLines(key))) lineSets.Add(ProbeCores.DefaultLines(key));
                foreach (string core in lineSets)
                    foreach (string ph in FlightPhase.All)
                    {
                        if (ph == FlightPhase.Blackout) continue;
                        List<PhraseScene> pool = t.ProbeScenesFor("probe_chat", core, ph, false,
                            sc => sc.McLines > 0 && ProbeRules.SceneFits(ProbeRules.ShapeOf(sc), false, true));
                        if (pool.Count == 0) noChat.Add(core + "/" + ph);
                    }
                Check(noChat.Count == 0, "v6 tables: every core has a probe_chat scene with MC in every phase outside blackout", Short(noChat, 6));
            }

            // unique keys and contiguous scene seq
            Dictionary<string, string> keyAt = new Dictionary<string, string>();
            List<string> dups = new List<string>();
            Dictionary<string, List<int>> seqs = new Dictionary<string, List<int>>();
            Dictionary<string, string> sceneFile = new Dictionary<string, string>();
            List<string> split = new List<string>();
            foreach (SrcRow r in rows)
            {
                string k = r["clip_key"];
                if (keyAt.ContainsKey(k)) dups.Add(k + " (" + r.Loc + ", first " + keyAt[k] + ")"); else keyAt[k] = r.Loc;
                int sq;
                if (!int.TryParse(r["seq"], out sq)) sq = -1;
                string sc = r["scene"];
                if (!seqs.ContainsKey(sc)) seqs[sc] = new List<int>();
                seqs[sc].Add(sq);
                string f0;
                if (sceneFile.TryGetValue(sc, out f0)) { if (f0 != r.File && !split.Contains(sc)) split.Add(sc + " (" + f0 + ", " + r.File + ")"); }
                else sceneFile[sc] = r.File;
            }
            Check(dups.Count == 0, "v3 tables: clip_key unique across all files", Short(dups, 5));
            List<string> gaps = new List<string>();
            foreach (KeyValuePair<string, List<int>> kv in seqs)
            {
                List<int> s = new List<int>(kv.Value); s.Sort();
                bool ok = true;
                for (int i = 0; i < s.Count; i++) if (s[i] != i + 1) ok = false;
                if (!ok) gaps.Add(kv.Key + " [" + string.Join(",", s.ConvertAll(x => x.ToString()).ToArray()) + "]");
            }
            Check(gaps.Count == 0 && split.Count == 0, "v3 tables: scene seq runs 1..n, each scene in one file (" + seqs.Count + " scenes)",
                  "gaps " + Short(gaps, 5) + "; split " + Short(split, 3));

            // scenes: intercom = crew only, 2 or more lines
            Dictionary<string, List<SrcRow>> byScene = new Dictionary<string, List<SrcRow>>();
            foreach (SrcRow r in rows)
            {
                if (!byScene.ContainsKey(r["scene"])) byScene[r["scene"]] = new List<SrcRow>();
                byScene[r["scene"]].Add(r);
            }
            Func<string, bool> isIntercom = sc => { List<SrcRow> l = byScene[sc]; return l.Count >= 2 && l.TrueForAll(x => x["role"] == "crew"); };
            List<string> seriousIc = new List<string>();
            foreach (string sc in byScene.Keys) if (isIntercom(sc) && IsSeriousTag(byScene[sc][0]["phase"])) seriousIc.Add(sc + " (" + byScene[sc][0]["phase"] + ")");
            Check(seriousIc.Count == 0, "v3 tables: no intercom scene in a serious phase", Short(seriousIc, 5));

            // minimum counts
            List<string> shortList = new List<string>();
            string have = "";
            foreach (string p in PhraseTable.SeriousPhases)
            {
                int n = 0;
                foreach (SrcRow r in rows)
                    if (r["event"] == "chatter" && r["band"] == "calm" && !isIntercom(r["scene"]) && (r["phase"] == p || r["phase"] == "serious")) n++;
                have += p + " " + n + " ";
                if (n < MinSeriousCalmRadio) shortList.Add(p + " " + n + "/" + MinSeriousCalmRadio);
            }
            Check(shortList.Count == 0, "v3 tables: calm radio chatter per serious phase >= " + MinSeriousCalmRadio + " (phase or serious)",
                  shortList.Count == 0 ? have.Trim() : "short: " + string.Join(", ", shortList.ToArray()));
            shortList.Clear(); have = "";
            foreach (string p in PhraseTable.CalmPhases)
            {
                int n = 0;
                foreach (SrcRow r in rows)
                    if (r["event"] == "chatter" && r["band"] == "calm" && (r["phase"] == p || r["phase"] == "calm")) n++;
                have += p + " " + n + " ";
                if (n < MinCalmRows) shortList.Add(p + " " + n + "/" + MinCalmRows);
            }
            Check(shortList.Count == 0, "v3 tables: calm chatter per calm phase >= " + MinCalmRows + " (phase or calm)",
                  shortList.Count == 0 ? have.Trim() : "short: " + string.Join(", ", shortList.ToArray()));
            shortList.Clear(); have = "";
            foreach (string c in PhraseTable.Causes)
            {
                if (c == "any") continue;
                int n = 0;
                foreach (SrcRow r in rows) if (r["cause"] == c) n++;
                have += c + " " + n + " ";
                if (n < MinPerCause) shortList.Add(c + " " + n + "/" + MinPerCause);
            }
            Check(shortList.Count == 0, "v3 tables: rows per cause >= " + MinPerCause,
                  shortList.Count == 0 ? have.Trim() : "short: " + string.Join(", ", shortList.ToArray()));

            // panic lines name their cause. Tense crew lines may be generic (cause any). With only one generic
            // tense scene (an MC line) that scene played every time the cause had just been talked about.
            List<string> noCause = new List<string>();
            foreach (SrcRow r in rows)
                if (r["role"] == "crew" && r["event"] == "chatter" && r["band"] == "panic"
                    && r["cause"] == "any" && !NonVerbal(r))
                    noCause.Add(r["clip_key"]);
            Check(noCause.Count == 0, "v3 tables: crew panic chatter has a cause (interjections excepted)", Short(noCause, 8));
            // probe_crew scenes: a probe row and a crew row, no MC, never in a serious phase
            var pcScenes = new Dictionary<string, List<SrcRow>>();
            foreach (SrcRow r in rows)
                if (r["event"] == "probe_crew")
                {
                    List<SrcRow> l;
                    if (!pcScenes.TryGetValue(r["scene"], out l)) pcScenes[r["scene"]] = l = new List<SrcRow>();
                    l.Add(r);
                }
            List<string> pcBadScenes = new List<string>();
            foreach (var kv in pcScenes)
            {
                bool probe = false, crew = false, mc = false;
                foreach (SrcRow r in kv.Value) { probe |= r["role"] == "probe"; crew |= r["role"] == "crew"; mc |= r["role"] == "mc"; }
                string ph = kv.Value[0]["phase"];
                if (!probe || !crew || mc || ph == "serious" || ph == "launch" || ph == "ascent" || ph == "reentry" || ph == "descent")
                    pcBadScenes.Add(kv.Key);
            }
            Check(pcScenes.Count >= 20 && pcBadScenes.Count == 0, "0.6.0 tables: probe_crew scenes have probe and crew rows, no MC, no serious phase",
                  pcScenes.Count + " scenes" + (pcBadScenes.Count > 0 ? ", bad: " + Short(pcBadScenes, 6) : ""));
            int genericTense = 0;
            foreach (SrcRow r in rows)
                if (r["event"] == "chatter" && r["band"] == "tense" && r["cause"] == "any" && r["seq"] == "1") genericTense++;
            Check(genericTense >= 30, "0.6.0 tables: at least 30 generic (cause any) tense scenes", genericTense.ToString());

            // no fire outside fire-related contexts (the game measures heat, not fire)
            List<string> fire = new List<string>();
            foreach (SrcRow r in rows)
            {
                bool hit = FireEn.IsMatch(r["english"]) || FireEs.IsMatch(r["spanish"]);
                bool ok = Array.IndexOf(FireOkEvents, r["event"]) >= 0 || r["cause"] == "heat" || r["cause"] == "plasma";
                if (hit && !ok) fire.Add(r["clip_key"] + " (" + r.Loc + ")");
            }
            Check(fire.Count == 0, "v3 tables: fire, flame, smoke, burning only in staging, throttle, burn, countdown or heat/plasma rows", Short(fire, 6));

            // Explosion words (PhraseTable.HasExplosionWord, plus the old explod/explot patterns) only in part_lost
            List<string> boom = new List<string>();
            int boomOk = 0;
            foreach (SrcRow r in rows)
            {
                bool hit = PhraseTable.HasExplosionWord(r["english"]) || PhraseTable.HasExplosionWord(r["spanish"])
                           || ExplodeEn.IsMatch(r["english"]) || ExplodeEs.IsMatch(r["spanish"]);
                if (!hit) continue;
                if (r["event"] == PhraseTable.ExplosionEvent) boomOk++;
                else boom.Add(r["clip_key"] + " (" + r.Loc + ")");
            }
            Check(boom.Count == 0, "v4 tables: explosion words only in event part_lost (" + boomOk + " part_lost rows use one)", Short(boom, 6));

            V4Sources(rows, t);

            // {body} in both texts or in neither
            List<string> body = new List<string>();
            int bodyRows = 0;
            foreach (SrcRow r in rows)
            {
                bool es = r["spanish"].Contains("{body}"), en = r["english"].Contains("{body}");
                // A subtitle-only row (probe) has no spanish, {body} sits only in english
                if (PhraseTable.IsSubtitleOnlyRole(r["role"])) { if (en) bodyRows++; continue; }
                if (es != en) body.Add(r["clip_key"]);
                if (es && en) bodyRows++;
            }
            Check(body.Count == 0, "v3 tables: {body} in both spanish and english or in neither (" + bodyRows + " rows with {body})", Short(body, 6));

            // kept from the first source table test
            int mcPanic = 0;
            foreach (PhraseEntry e in t.Entries)
            {
                if (e.Role == "mc" && e.Band == "panic") mcPanic++;
            }
            Check(mcPanic >= 3, "v3 tables: calm MC panic answers exist",
                  mcPanic + " MC panic lines");
            int sep = 0, ign = 0, anyKind = 0;
            foreach (PhraseScene psc in t.ScenesFor("staging", null, null))
            {
                StageKind sk = PacingRules.StagingSceneKind(psc.Id, psc.Topic);
                if (sk == StageKind.Separation) sep++; else if (sk == StageKind.Ignition) ign++; else anyKind++;
            }
            Check(sep >= 3 && ign >= 3 && anyKind >= 2, "v3 tables: separation, ignition and neutral staging scenes", sep + " / " + ign + " / " + anyKind);
            // what the pilot can say when a stage comes off, from the table that ships
            var stgErrors = new List<string>();
            PhraseTable launch = PhraseTable.Parse(DialogueTable.Parse(System.IO.File.ReadAllLines("GameData/Lonapse/Phrases/Crew/launch.tsv"), "launch.tsv", stgErrors).SceneRows(), stgErrors);
            string wrong = "";
            int parted = 0, lit = 0;
            foreach (PhraseScene psc in launch.ScenesFor("staging", null, null))
            {
                StageKind sk = PacingRules.StagingSceneKind(psc.Id, psc.Topic);
                bool engine = psc.Lines.Exists(l => System.Text.RegularExpressions.Regex.IsMatch(l.English ?? "", @"\b(ignition|lit|thrust|engines?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
                if (sk == StageKind.Separation) parted++; else if (sk == StageKind.Ignition) lit++;
                if (engine != (sk == StageKind.Ignition)) wrong += psc.Id + " ";
            }
            Check(wrong == "" && parted >= 5 && lit >= 8, "staging: ignition lines only play for an engine, never when a stage comes off", wrong + parted + " / " + lit);
        }

        // ---- source checks: new columns, scene agreement, topics and the minimum scene counts ----
        static string Col(SrcRow r, string c) { string v = r[c]; return string.IsNullOrEmpty(v) ? "any" : v; }

        static readonly System.Text.RegularExpressions.Regex JokeWords = new System.Text.RegularExpressions.Regex(
            @"\b(haha\w*|jaja\w*|lol|joke\w*|broma\w*|chiste\w*|funny|gracios\w*|snacks?|banana\w*|oops|whee+|yay|hooray|yupi)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static void V4Sources(List<SrcRow> rows, PhraseTable t)
        {
            // values of the new columns (a file without them reads as any)
            List<string> badVal = new List<string>();
            foreach (SrcRow r in rows)
            {
                if (Array.IndexOf(PhraseTable.Traits, Col(r, "trait")) < 0) badVal.Add(r["clip_key"] + " trait " + r["trait"]);
                if (Array.IndexOf(PhraseTable.Personas, Col(r, "persona")) < 0) badVal.Add(r["clip_key"] + " persona " + r["persona"]);
                if (Array.IndexOf(PhraseTable.TopicsFor(r["event"]), Col(r, "topic")) < 0) badVal.Add(r["clip_key"] + " topic " + r["topic"] + " on " + r["event"]);
            }
            Check(badVal.Count == 0, "v4 tables: trait, persona and topic values are known, topic only on science and soi_enter", Short(badVal, 6));

            Dictionary<string, List<SrcRow>> byScene = new Dictionary<string, List<SrcRow>>();
            List<string> order = new List<string>();
            foreach (SrcRow r in rows)
            {
                if (!byScene.ContainsKey(r["scene"])) { byScene[r["scene"]] = new List<SrcRow>(); order.Add(r["scene"]); }
                byScene[r["scene"]].Add(r);
            }
            List<string> mixed = new List<string>();
            foreach (string sc in order)
            {
                SrcRow h = byScene[sc][0];
                foreach (SrcRow r in byScene[sc])
                    if (Col(r, "trait") != Col(h, "trait") || Col(r, "persona") != Col(h, "persona") || Col(r, "topic") != Col(h, "topic"))
                    { mixed.Add(sc); break; }
            }
            Check(mixed.Count == 0, "v4 tables: all rows of a scene share trait, persona and topic", Short(mixed, 6));

            // scene list per event. A scene's tags come from its first row.
            Func<string, List<List<SrcRow>>> scenes = ev =>
            {
                List<List<SrcRow>> l = new List<List<SrcRow>>();
                foreach (string sc in order) if (byScene[sc][0]["event"] == ev) l.Add(byScene[sc]);
                return l;
            };
            Func<List<SrcRow>, bool> hasMc = l => l.Exists(x => x["role"] == "mc");
            Func<List<SrcRow>, bool> mcOnly = l => l.TrueForAll(x => x["role"] == "mc");

            // soi_enter: 10 scenes with {body}, 3 home scenes
            {
                List<List<SrcRow>> s = scenes("soi_enter");
                int any = 0, home = 0;
                List<string> noBody = new List<string>();
                foreach (List<SrcRow> l in s)
                {
                    if (Col(l[0], "topic") == "home") { home++; continue; }
                    any++;
                    if (!l.Exists(x => x["english"].Contains("{body}"))) noBody.Add(l[0]["scene"]);
                }
                Check(any >= 10 && home >= 3 && noBody.Count == 0, "v4 tables: soi_enter >= 10 {body} scenes and >= 3 home scenes",
                      any + " any, " + home + " home, without {body}: " + Short(noBody, 4));
            }
            // science: the crew science talk is runtime only (Phrases/Runtime/science_talk.tsv), so the recorded
            // tables have no crew science scene. Only the probe scenes of the event (probe_events, probe_cores) stay.
            {
                List<List<SrcRow>> s = scenes("science");
                List<string> crew = new List<string>();
                foreach (List<SrcRow> l in s)
                    if (l.Exists(x => x["role"] == "crew" || (x["role"] == "mc" && !l.Exists(y => y["role"] == "probe")))) crew.Add(l[0]["scene"]);
                Check(crew.Count == 0, "v4 tables: no recorded crew science scene, science talk is runtime only (" + s.Count + " probe scenes)", Short(crew, 6));
            }
            // part_lost: 4 calm, 8 tense crew, 6 panic, 6 MC tense replies
            {
                List<List<SrcRow>> s = scenes("part_lost");
                int calm = s.FindAll(l => l[0]["band"] == "calm").Count;
                int tense = s.FindAll(l => l[0]["band"] == "tense" && !mcOnly(l)).Count;
                int panic = s.FindAll(l => l[0]["band"] == "panic").Count;
                int mc = s.FindAll(l => l[0]["band"] == "tense" && mcOnly(l)).Count;
                Check(calm >= 4 && tense >= 8 && panic >= 6 && mc >= 6, "v4 tables: part_lost >= 4 calm, 8 tense, 6 panic, 6 MC tense scenes",
                      calm + " / " + tense + " / " + panic + " / " + mc);
            }
            // power: power_low 6 (3 engineer), power_ok 3
            {
                List<List<SrcRow>> lo = scenes("power_low"), ok = scenes("power_ok");
                int eng = lo.FindAll(l => Col(l[0], "trait") == "engineer").Count;
                Check(lo.Count >= 6 && eng >= 3 && ok.Count >= 3, "v4 tables: power_low >= 6 scenes (>= 3 engineer), power_ok >= 3",
                      lo.Count + " (" + eng + " engineer), " + ok.Count);
            }
            // signal: lost 8 single + 3 two-line crew scenes and no MC row, back 6
            {
                List<List<SrcRow>> lost = scenes("signal_lost"), back = scenes("signal_back");
                int single = lost.FindAll(l => l.Count == 1).Count, multi = lost.FindAll(l => l.Count >= 2).Count;
                int mcRows = 0;
                foreach (List<SrcRow> l in lost) foreach (SrcRow r in l) if (r["role"] == "mc") mcRows++;
                Check(single >= 8 && multi >= 3, "v4 tables: signal_lost >= 8 single and >= 3 two-line scenes", single + " / " + multi);
                Check(lost.Count > 0 && mcRows == 0, "v4 tables: signal_lost has no MC rows (Control cannot hear the crew)", mcRows + " MC rows");
                Check(back.Count >= 6, "v4 tables: signal_back >= 6 scenes", back.Count.ToString());
            }
            // crew_lost: 6 MC single + 3 crew, no joke words, not tagged calm
            {
                List<List<SrcRow>> s = scenes("crew_lost");
                int mc = s.FindAll(l => mcOnly(l)).Count, crew = s.FindAll(l => !hasMc(l) || !mcOnly(l)).Count;
                Check(mc >= 6 && crew >= 3, "v4 tables: crew_lost >= 6 MC and >= 3 crew scenes", mc + " / " + crew);
                List<string> joke = new List<string>();
                foreach (List<SrcRow> l in s)
                    foreach (SrcRow r in l)
                        if (JokeWords.IsMatch(r["english"]) || JokeWords.IsMatch(r["spanish"]) || PhraseTable.IsCalmPhase(r["phase"])
                            || r["band"] == "calm")
                            joke.Add(r["clip_key"]);
                Check(s.Count > 0 && joke.Count == 0, "v4 tables: crew_lost rows have no joke words, no calm phase, no calm band", Short(joke, 6));
            }
            // persona and trait groups: >= 4 scenes each
            {
                List<string> shortG = new List<string>();
                string have = "";
                foreach (string col in new string[] { "persona", "trait" })
                {
                    string[] vals = col == "persona" ? PhraseTable.Personas : PhraseTable.Traits;
                    foreach (string v in vals)
                    {
                        if (v == "any") continue;
                        int n = 0;
                        foreach (string sc in order) if (Col(byScene[sc][0], col) == v) n++;
                        have += v + " " + n + " ";
                        if (n < 4) shortG.Add(col + " " + v + " " + n + "/4");
                    }
                }
                Check(shortG.Count == 0, "v4 tables: every persona and every trait has >= 4 scenes",
                      shortG.Count == 0 ? have.Trim() : "short: " + string.Join(", ", shortG.ToArray()));
            }
            // tourists: enough intercom dialogues for each pair, calm and tense, and radio scenes with Mission Control
            {
                var need = new List<string>();
                foreach (string tr in new[] { "tourist", "to_tourist", "tourist_pair" })
                    foreach (string band in new[] { "calm", "tense" })
                    {
                        int n = 0;
                        foreach (string sc in order)
                        {
                            List<SrcRow> l = byScene[sc];
                            if (Col(l[0], "trait") == tr && l[0]["band"] == band && l.Count >= 2 && !hasMc(l)) n++;
                        }
                        int min = band == "calm" ? 14 : 5;
                        if (n < min) need.Add(tr + " " + band + " " + n + "/" + min);
                    }
                int radio = 0, tense = 0, panic = 0, withProbe = 0, stageJoke = 0;
                foreach (string sc in order)
                {
                    List<SrcRow> l = byScene[sc];
                    if (Col(l[0], "trait") != "tourist") continue;
                    bool probeRow = false;
                    foreach (SrcRow r in l) if (r["role"] == "probe") probeRow = true;
                    if (l[0]["event"] == "probe_crew" && probeRow) { if (Col(l[0], "topic") == "staging") stageJoke++; else withProbe++; continue; }
                    if (l[0]["event"] != "chatter" || (l.Count >= 2 && !hasMc(l))) continue; // radio only, not intercom
                    if (l[0]["band"] == "calm" && hasMc(l)) radio++;
                    if (l[0]["band"] == "tense") tense++;
                    if (l[0]["band"] == "panic") panic++;
                }
                if (radio < 12) need.Add("tourist radio " + radio + "/12");
                // under stress a tourist only says tourist lines on the radio, so there must be plenty
                if (tense < 20) need.Add("tourist tense radio " + tense + "/20");
                if (panic < 12) need.Add("tourist panic radio " + panic + "/12");
                if (withProbe < 12) need.Add("tourist with the probe " + withProbe + "/12");
                if (stageJoke < 6) need.Add("tourist calls the stage " + stageJoke + "/6");
                Check(need.Count == 0, "v4 tables: tourists have their own dialogues for every pair (tourist to crew, crew to tourist, two tourists) and radio scenes",
                      string.Join(", ", need.ToArray()));
            }
            // persona scenes are crew lines: a persona scene must have a crew line (the persona is the crew speaker's)
            {
                List<string> noCrew = new List<string>();
                foreach (string sc in order)
                {
                    List<SrcRow> l = byScene[sc];
                    if ((Col(l[0], "persona") != "any" || Col(l[0], "trait") != "any") && mcOnly(l)) noCrew.Add(sc);
                }
                Check(noCrew.Count == 0, "v4 tables: trait and persona scenes have a crew line", Short(noCrew, 6));
            }
            // the C# loader sees the same tags
            {
                int tagged = 0, agree = 0;
                foreach (PhraseScene ps in t.Scenes)
                {
                    List<SrcRow> l;
                    if (!byScene.TryGetValue(ps.Id, out l)) continue;
                    if (ps.Trait == "any" && ps.Persona == "any" && ps.Topic == "any") continue;
                    tagged++;
                    if (ps.Trait == Col(l[0], "trait") && ps.Persona == Col(l[0], "persona") && ps.Topic == Col(l[0], "topic")) agree++;
                }
                Check(tagged > 0 && agree == tagged, "v4 tables: PhraseTable scenes carry the trait, persona and topic of the source", agree + "/" + tagged);
            }
        }

        // feeds a constant input from t0 to t1 (step dt), returns the first time Current equals want (NaN if never)
        static double Feed(FlightPhaseClassifier c, PhaseInput i, double t0, double t1, double dt, string want)
        {
            double first = double.NaN;
            for (double t = t0; t < t1 - 1e-9; t += dt)
                if (c.Update(i, t) == want && double.IsNaN(first)) first = t;
            return first;
        }

        static PhaseInput In(PhaseSituation s, double vs, double alt, double h, double mach, double thr)
        {
            PhaseInput i = new PhaseInput();
            i.situation = s; i.verticalSpeed = vs; i.altitude = alt; i.height = h; i.atmosphereDepth = 70000;
            i.atmDensity = alt < 70000 ? 1.2 * Math.Exp(-alt / 5600.0) : 0; i.mach = mach; i.throttle = thr; i.srfSpeed = Math.Abs(vs);
            return i;
        }

        public static void Run()
        {
            // ---- FlightPhase.Matches and BodyKey ----
            object[][] cases = {
                new object[] { "any", "blackout", true }, new object[] { "", "coast", true }, new object[] { null, "orbit", true },
                new object[] { "serious", "launch", true }, new object[] { "serious", "descent", true }, new object[] { "serious", "orbit", false },
                new object[] { "serious", "blackout", false }, new object[] { "calm", "landed", true }, new object[] { "calm", "prelaunch", true },
                new object[] { "calm", "reentry", false }, new object[] { "calm", "blackout", false }, new object[] { "orbit", "orbit", true },
                new object[] { "orbit", "coast", false }, new object[] { "blackout", "blackout", true }, new object[] { "launch", null, false },
                new object[] { "any", null, true } };
            List<string> wrong = new List<string>();
            foreach (object[] c in cases)
                if (FlightPhase.Matches((string)c[0], (string)c[1]) != (bool)c[2]) wrong.Add((c[0] ?? "null") + "/" + (c[1] ?? "null"));
            Check(wrong.Count == 0, "phase: Matches table (" + cases.Length + " cases)", Short(wrong, 5));
            Check(FlightPhase.Matches("idle", "prelaunch") && FlightPhase.Matches("idle", "orbit")
                && FlightPhase.Matches("idle", "coast") && FlightPhase.Matches("idle", "landed")
                && !FlightPhase.Matches("idle", "launch") && !FlightPhase.Matches("idle", "ascent")
                && !FlightPhase.Matches("idle", "reentry") && !FlightPhase.Matches("idle", "descent")
                && !FlightPhase.Matches("idle", "blackout"),
                "phase idle keeps the quieter flight stages separate from serious stages and blackout", null);
            Check(FlightPhase.Normalize("calm") == "idle" && FlightPhase.Normalize("idle") == "idle"
                && PhraseTable.PhaseMatches("calm", "orbit") && PhraseTable.PhaseMatches("orbit", "idle")
                && !PhraseTable.PhaseMatches("calm", "reentry"),
                "legacy phase calm maps to idle without changing when its scenes play", null);
            Check(FlightPhase.Normalize("goofy") == "idle" && FlightPhase.Matches("goofy", "orbit")
                && !FlightPhase.Matches("goofy", "ascent") && PhraseTable.PhaseMatches("goofy", "landed"),
                "legacy mod phase spelling remains compatible", null);
            var legacyPhaseErrors = new List<string>();
            var legacyPhaseTable = PhraseTable.Parse(new List<string> {
                "clip_key\tevent\tseverity\tband\trole\tscene\tseq\tgender\tphase\tcause\tspanish\tenglish",
                "legacy_phase_1\tchatter\tchatter\tcalm\tmc\tlegacy_phase\t1\tm\tgoofy\tany\tHola\tHello" }, legacyPhaseErrors);
            Check(legacyPhaseErrors.Count == 0 && legacyPhaseTable.Get("legacy_phase_1").Phase == "idle"
                && legacyPhaseTable.Get("legacy_phase_1").Band == "calm",
                "legacy table phase normalizes to idle while its calm voice band stays unchanged", null);

            bool agree = true;
            foreach (string row in PhraseTable.Phases)
                foreach (string cur in FlightPhase.All)
                    if (FlightPhase.Matches(row, cur) != PhraseTable.PhaseMatches(row, cur)) agree = false;
            Check(agree, "phase: FlightPhase.Matches and PhraseTable.PhaseMatches agree for every concrete phase", null);
            Check(FlightPhase.IsSerious("reentry") && !FlightPhase.IsSerious("orbit") && FlightPhase.IsCalm("coast") && !FlightPhase.IsCalm("blackout"),
                  "phase: IsSerious and IsCalm", null);
            Check(FlightPhase.BodyKey("Sun") == "kerbol" && FlightPhase.BodyKey("Mun") == "mun" && FlightPhase.BodyKey("Kerbin") == "kerbin"
                  && FlightPhase.BodyKey("Foo") == "generic" && FlightPhase.BodyKey(null) == "generic" && FlightPhase.BodyKey("") == "generic",
                  "phase: BodyKey Sun->kerbol, Mun->mun, Foo->generic, null->generic", FlightPhase.BodyKey("Sun") + " " + FlightPhase.BodyKey("Foo"));

            // ---- classifier: a whole flight on Kerbin (atmosphere 70 km), 0.5 s steps ----
            {
                FlightPhaseClassifier c = new FlightPhaseClassifier();
                double dt = 0.5;
                List<string> seen = new List<string>();
                Action<string> note = p => { if (seen.Count == 0 || seen[seen.Count - 1] != p) seen.Add(p); };
                double t = 0;
                for (; t < 10; t += dt) note(c.Update(In(PhaseSituation.PRELAUNCH, 0, 70, 0, 0, 0), t));
                bool padOk = c.Current == FlightPhase.Prelaunch;
                // KSP spawns a vessel at 50 % throttle: throttle on the pad is still prelaunch
                note(c.Update(In(PhaseSituation.PRELAUNCH, 0, 70, 0, 0, 1), t)); t += dt;
                padOk = padOk && c.Current == FlightPhase.Prelaunch;
                bool launchInstant = true;
                double liftoff = t, alt = 70, vs = 80;
                double ascentAt = double.NaN;
                for (; t < 150; t += dt)
                {
                    alt += vs * dt;
                    note(c.Update(In(PhaseSituation.FLYING, vs, alt, alt - 70, alt < 20000 ? 1.5 : 4, 1), t));
                    if (c.Current == FlightPhase.Ascent && double.IsNaN(ascentAt)) ascentAt = t;
                    if (t - liftoff < 1 && c.Current != FlightPhase.Launch) launchInstant = false;
                    vs += 4 * dt;
                }
                Check(padOk && launchInstant, "phase: pad gives prelaunch (also at throttle), liftoff gives launch at once", null);
                Check(!double.IsNaN(ascentAt) && ascentAt >= liftoff + 20, "phase: launch becomes ascent after 20 s and 1500 m (plus the 5 s hold)",
                      "ascent at +" + (ascentAt - liftoff).ToString("0.0") + " s");
                // above the atmosphere, still thrusting: ascent, then orbit
                note(c.Update(In(PhaseSituation.SUB_ORBITAL, 50, 75000, 75000, 0, 1), t)); t += dt;
                bool burnAscent = c.Current == FlightPhase.Ascent;
                double orbitAt = Feed(c, In(PhaseSituation.ORBITING, 0, 80000, 80000, 0, 0), t, t + 30, dt, FlightPhase.Orbit);
                note(c.Current);
                Check(burnAscent && Math.Abs(orbitAt - t - 5) < 0.01, "phase: circularisation stays ascent, orbit 5 s after ORBITING", (orbitAt - t).ToString("0.0"));
                t += 30;
                double reAt = Feed(c, In(PhaseSituation.SUB_ORBITAL, -600, 60000, 60000, 6, 0), t, t + 30, dt, FlightPhase.Reentry);
                note(c.Current);
                Check(Math.Abs(reAt - t - 5) < 0.01, "phase: falling in the atmosphere at mach 6 gives reentry after 5 s", (reAt - t).ToString("0.0"));
                t += 30;
                double keep = Feed(c, In(PhaseSituation.FLYING, -300, 30000, 30000, 2, 0), t, t + 20, dt, FlightPhase.Descent);
                Check(double.IsNaN(keep) && c.Current == FlightPhase.Reentry, "phase: reentry holds down to mach 1.5", c.Current);
                t += 20;
                double deAt = Feed(c, In(PhaseSituation.FLYING, -200, 15000, 15000, 0.8, 0), t, t + 30, dt, FlightPhase.Descent);
                note(c.Current);
                Check(Math.Abs(deAt - t - 5) < 0.01, "phase: subsonic fall gives descent after 5 s", (deAt - t).ToString("0.0"));
                t += 30;
                double laAt = Feed(c, In(PhaseSituation.LANDED, 0, 70, 0, 0, 0), t, t + 30, dt, FlightPhase.Landed);
                note(c.Current);
                Check(Math.Abs(laAt - t - 5) < 0.01, "phase: LANDED gives landed after 5 s", (laAt - t).ToString("0.0"));
                string path = string.Join(" ", seen.ToArray());
                Check(path == "prelaunch launch ascent orbit reentry descent landed", "phase: flight runs prelaunch, launch, ascent, orbit, reentry, descent, landed", path);
            }

            // ---- classifier: hysteresis holds a change for 5 s ----
            {
                FlightPhaseClassifier c = new FlightPhaseClassifier();
                PhaseInput orbit = In(PhaseSituation.ORBITING, 0, 80000, 80000, 0, 0);
                PhaseInput esc = In(PhaseSituation.ESCAPING, 0, 9e6, 9e6, 0, 0);
                c.Update(orbit, 0);
                bool first = c.Current == FlightPhase.Orbit;
                double t = 0.1;
                for (; t < 4.85; t += 0.1) c.Update(esc, t);
                bool held = c.Current == FlightPhase.Orbit;
                c.Update(orbit, t); t += 0.1;           // the blip ends, the hold restarts
                double startEsc = t;
                for (; t < startEsc + 4.95; t += 0.1) c.Update(esc, t);
                bool stillHeld = c.Current == FlightPhase.Orbit;
                c.Update(esc, startEsc + 5.0);
                Check(first && held && stillHeld && c.Current == FlightPhase.Coast,
                      "phase: first update is instant, a 4.8 s change is held, a 5 s change goes through", c.Current);
                c.Update(orbit, 100); c.Update(orbit, 50); // time goes back (quickload): restart the hold
                c.Update(orbit, 54.9);
                bool back = c.Current == FlightPhase.Coast;
                c.Update(orbit, 55.0);
                Check(back && c.Current == FlightPhase.Orbit, "phase: time going backwards restarts the 5 s hold", c.Current);
                FlightPhaseClassifier eva = new FlightPhaseClassifier();
                PhaseInput ev = In(PhaseSituation.PRELAUNCH, 0, 70, 0, 0, 1); ev.isEva = true;
                Check(eva.Update(ev, 0) == FlightPhase.Landed, "phase: a kerbal on EVA on the pad is landed, not launch", eva.Current);
                Check(new FlightPhaseClassifier().Candidate(In(PhaseSituation.FLYING, 100, 5000, 5000, 1, 1), 0) == FlightPhase.Ascent,
                      "phase: a vessel loaded in flight (no liftoff seen) is never launch", null);
            }

            Check(CabinAmbience.RattleLevel(true, 0, 100) == 0f
                  && CabinAmbience.RattleLevel(false, 100, 100) == 0f
                  && CabinAmbience.RattleLevel(true, 100, 100) == 1f
                  && CabinAmbience.RattleLevel(true, 25, 100) == 0.5f
                  && CabinAmbience.RattleLevel(true, double.NaN, 100) == 0f,
                  "cabin rattle: actual thrust, partial output, no thrust, outside IVA and invalid data", null);
            {
                bool calmSafe = true;
                foreach (float stress in new[] { 0f, 0.1f, 0.199f, 0.2f })
                    for (int stock = -10; stock <= 10; stock++)
                        for (int mood = -10; mood <= 10; mood++)
                            foreach (float weight in new[] { 0f, 0.5f, 1f })
                            {
                                float face = FaceMath.FaceMood(mood / 10f, weight, stock / 10f, stress, 0.3f, 0.7f);
                                if (face < 0f || face > 1f) calmSafe = false;
                                foreach (float sign in new[] { -1f, 1f })
                                {
                                    float blended = FaceMath.Blend(sign * stock / 10f, face, weight, sign);
                                    if (FaceMath.LimitFear(sign * blended, stress) < 0f) calmSafe = false;
                                }
                            }
                Check(calmSafe, "face: stock panic, fearful lines, listeners and partial blend cannot frighten calm crew", null);
                Near(FaceMath.LimitFear(-1f, 0.25f), -0.5, 1e-5, "face: fear eases in above 0.2 stress");
                Check(FaceMath.LimitFear(-1f, 0.20001f) > -0.0001f
                      && FaceMath.LimitFear(-1f, 0.3f) == -1f,
                      "face: no sudden jump at the calm threshold, full range restored at 0.3", null);
            }

            // ---- MouthMath ----
            {
                // loudness track: 1 kHz stereo, 0.1 s quiet tone, 0.1 s silence, 0.1 s loud tone
                int fr = 1000;
                var data = new float[300 * 2];
                for (int i = 0; i < 300; i++)
                {
                    float amp = i < 100 ? 0.1f : (i < 200 ? 0f : 0.4f);
                    float x = amp * (i % 2 == 0 ? 1f : -1f);
                    data[2 * i] = x; data[2 * i + 1] = x;
                }
                float[] env = MouthMath.Envelope(data, 2, fr, MouthMath.EnvelopeFrame);
                Check(env != null && env.Length == 30 && Math.Abs(env[25] - 1f) < 1e-4 && env[15] == 0f && Math.Abs(env[5] - 0.25f) < 0.01f,
                      "mouth track: one frame per 10 ms, scaled so the loud part is 1, silence 0",
                      env == null ? "null" : env.Length + " " + env[5] + " " + env[15] + " " + env[25]);
                Check(MouthMath.EnvelopeAt(env, 0.01f, 0.255f) > 0.99f && MouthMath.EnvelopeAt(env, 0.01f, 0.5f) == 0f
                      && MouthMath.EnvelopeAt(env, 0.01f, -1f) == 0f && MouthMath.EnvelopeAt(null, 0.01f, 0.1f) == 0f
                      && MouthMath.Envelope(null, 1, 1000, 0.01f) == null,
                      "mouth track: read at a clip time, 0 outside the clip", "");
                Check(MouthMath.EnvelopeOpen(0.1f) == 0f && MouthMath.EnvelopeOpen(0.8f) == 1f && MouthMath.EnvelopeOpen(1f) == 1f
                      && Math.Abs(MouthMath.EnvelopeOpen(0.46f) - 0.5f) < 1e-4,
                      "mouth track: closed in pauses, wide on the loud syllables", "");
                Check(FaceMath.HeldMood(0.8f, -0.6f, 0.4f, 0.3f, 0.7f) == -0.6f && FaceMath.HeldMood(-1f, -0.6f, 0.4f, 0.3f, 0.7f) == -1f
                      && FaceMath.HeldMood(0.8f, 0f, 0.1f, 0.3f, 0.7f) == 0.8f && FaceMath.HeldMood(0.8f, 0f, 1f, 0.3f, 0.7f) == -1f
                      && Math.Abs(FaceMath.HeldMood(0.8f, 0f, 0.7f, 0.3f, 0.7f) - FaceMath.FaceAtPanic) < 1e-5
                      && FaceMath.HeldMood(-0.5f, 0.5f, 0.4f, 0.3f, 0.7f) == -0.5f,
                      "face: a calm line keeps a scared face scared, stress caps the grin, a fearful line still shows", "");
                // the thresholds of a real test crew (KSP.log 2026-11-06): Sidfrod 0.29/0.66, Mae (badass) 0.35/0.83
                Check(FaceMath.StressCap(0.2f, 0.29f, 0.66f) == 1f && FaceMath.StressCap(0.29f, 0.29f, 0.66f) == 1f
                      && Math.Abs(FaceMath.StressCap(0.66f, 0.29f, 0.66f) + 0.5f) < 1e-5 && FaceMath.StressCap(1f, 0.29f, 0.66f) == -1f
                      && Math.Abs(FaceMath.StressCap(0.83f, 0.35f, 0.83f) + 0.5f) < 1e-5,
                      "face: free below the own tenseAt, clearly scared at the own panicAt, full fear at 1", "");
                Check(FaceMath.StressCap(0.66f, 0.35f, 0.83f) > FaceMath.StressCap(0.66f, 0.29f, 0.66f) + 0.2f,
                      "face: at the same stress a braver kerbal (later thresholds) looks less scared", "");
                // halfway from tenseAt to panicAt the face is already scared, not neutral
                Check(FaceMath.StressCap(0.5f, 0.31f, 0.69f) < -0.15f && FaceMath.StressCap(0.405f, 0.31f, 0.69f) <= 1e-5f
                      && FaceMath.StressCap(0.33f, 0.31f, 0.69f) > 0.5f,
                      "face: the grin goes first, then the fear grows from a quarter of the way to panicAt", "");
                // the stock face (a grin at G) no longer waters the fear down under stress
                Check(FaceMath.StressWeight(0.8f, 0.1f, 0.31f, 0.69f) == 0.8f && FaceMath.StressWeight(0.8f, 0.69f, 0.31f, 0.69f) == 1f
                      && FaceMath.StressWeight(0.8f, 0.5f, 0.31f, 0.69f) > 0.8f && FaceMath.StressWeight(0.8f, float.NaN, 0.31f, 0.69f) == 0.8f,
                      "face: the face weight grows to 1 at panicAt", "");
                // vessel stress 0.8, an average kerbal (sk 0.8, 0.31/0.69), stock grinning at G: clearly scared
                float g = FaceMath.FaceMood(0f, 0f, 0.6f, 0.8f, 0.31f, 0.69f);
                float shown = FaceMath.Blend(0.6f, g, FaceMath.StressWeight(0.8f, 0.8f, 0.31f, 0.69f), 1f);
                Check(shown < -0.6f, "face: at 0.8 stress past panicAt the face is scared even while stock KSP grins", shown.ToString("0.00"));
                bool down = true; float prevCap = 2f;
                for (int i = 0; i <= 40; i++) { float c = FaceMath.StressCap(i / 40f, 0.31f, 0.69f); if (c > prevCap + 1e-6f) down = false; prevCap = c; }
                Check(down, "face: fear grows step by step with stress (never less scared at more stress)", "");
                Check(FaceMath.StressCap(0.5f, float.NaN, float.NaN) <= 1f && FaceMath.StressCap(float.NaN, 0.3f, 0.7f) == 1f
                      && FaceMath.StressCap(1f, 0.3f, 1.05f) >= -1f && FaceMath.StressCap(0.9f, 0.5f, 0.5f) < FaceMath.FaceAtPanic + 1e-5f,
                      "face: bad or crossed thresholds (escalated panicAt over 1, panicAt = tenseAt) stay sane", "");
                Check(FaceMath.ListenerMood(-1f, 0.1f, 0.35f, 0.83f) == 0f
                      && Math.Abs(FaceMath.ListenerMood(-1f, 0.83f, 0.35f, 0.83f) + 0.5f) < 1e-5
                      && Math.Abs(FaceMath.ListenerMood(-0.5f, 1f, 0.35f, 0.83f) + 0.25f) < 1e-5
                      && Math.Abs(FaceMath.ListenerMood(0.8f, 0.9f, 0.35f, 0.83f) - 0.4f) < 1e-5,
                      "face: a calm listener does not copy a panicking speaker's fear, a stressed one may, a grin still passes", "");
                Check(DcMath.CrewDistortion(1f, 0f, true) == 0f && Math.Abs(DcMath.CrewDistortion(1f, 1f, true) - 0.1f) < 1e-5
                      && Math.Abs(DcMath.CrewDistortion(1f, 0f, false) - 0.3f) < 1e-5 && DcMath.CrewDistortion(0.4f, 0f, false) == 0f,
                      "voice: a recorded panic clip gets no stress distortion on top, a calm line none, a stressed one at most 0.3", "");
                var tour = new Persona(0.5f, 0.5f, false, false, "Tourist");
                var pilot = new Persona(0.5f, 0.5f, false, false, "Pilot");
                Check(tour.IsTourist && !pilot.IsTourist && tour.TraitMatches("tourist_pair") && !pilot.TraitMatches("tourist_pair")
                      && pilot.TraitMatches("to_tourist") && !tour.TraitMatches("to_tourist") && !pilot.TraitMatches("tourist"),
                      "tourist: pair traits check speaker A (tourist_pair a tourist, to_tourist anyone else)", "");
                Check(Persona.PairFits("tourist_pair", true, true) && !Persona.PairFits("tourist", true, true) && !Persona.PairFits("any", true, true)
                      && Persona.PairFits("tourist", true, false) && !Persona.PairFits("any", true, false)
                      && Persona.PairFits("to_tourist", false, true) && !Persona.PairFits("any", false, true) && !Persona.PairFits("pilot", false, true)
                      && Persona.PairFits("any", false, false) && Persona.PairFits("pilot", false, false)
                      && !Persona.PairFits("tourist", false, false) && !Persona.PairFits("to_tourist", false, false) && !Persona.PairFits("tourist_pair", false, false),
                      "tourist: an intercom chat with a tourist only takes the dialogues written for that pair, one without never a tourist scene", "");
                Check(!Persona.RadioFits("any", "staging", "none", true) && Persona.RadioFits("tourist", "staging", "none", true)
                      && Persona.RadioFits("any", "staging", "none", false) && !Persona.RadioFits("any", "chatter", "calm", true)
                      && Persona.RadioFits("tourist", "chatter", "calm", true) && !Persona.RadioFits("any", "chatter", "panic", true)
                      && !Persona.RadioFits("any", "chatter", "tense", true) && !Persona.RadioFits("any", "chatter", "panic", true)
                      && Persona.RadioFits("tourist", "chatter", "tense", true)
                      && !Persona.RadioFits("any", "power_low", "tense", true) && !Persona.RadioFits("to_tourist", "chatter", "calm", false)
                      && !Persona.RadioFits("tourist_pair", "chatter", "calm", true),
                      "tourist: on the radio a tourist only says tourist scenes (calm and stressed), pair scenes never on the radio", "");
                Check(Persona.ChatSideFits(null, "pilot brave") && !Persona.ChatSideFits(null, "tourist") && !Persona.ChatSideFits("pilot", "tourist")
                      && Persona.ChatSideFits("tourist", "tourist dim") && RuntimeLines.JobOk("tourist", "tourist dim"),
                      "tourist: a runtime chat side only takes a tourist when it asks for one", "");
                Check(Array.IndexOf(PhraseTable.TopicsFor("probe_crew"), "staging") > 0 && Array.IndexOf(PhraseTable.TopicsFor("chatter"), "staging") < 0,
                      "tourist: probe_crew has the staging topic (a tourist calls the stage, the probe reacts)", "");
                Check(PhraseTable.PartTopicOk("prechute", false, false, true, false) && !PhraseTable.PartTopicOk("prechute", false, false, true, true)
                      && !PhraseTable.PartTopicOk("prechute", false, false, false, false) && PhraseTable.PartTopicOk("chuteopen", false, false, false, true)
                      && !PhraseTable.PartTopicOk("chuteopen", false, false, true, false) && !PhraseTable.PartTopicOk("heatshield", true, false, true, true)
                      && PhraseTable.PartTopicOk("heatshield", false, true, false, false) && !PhraseTable.PartTopicOk("solar", false, true, true, true)
                      && PhraseTable.PartTopicOk("any", false, false, false, false),
                      "parts: arm-the-chutes talk only before any chute opens, chute-open talk only after, shield talk only with a shield", "");
                Check(FaceMath.IdleMood(0.8f, 0.1f, 0.3f, 0.7f) == 0.8f && FaceMath.IdleMood(0.8f, 1f, 0.3f, 0.7f) == -1f
                      && FaceMath.IdleMood(-0.8f, 0.4f, 0.3f, 0.7f) == -0.8f && Math.Abs(FaceMath.IdleMood(0.8f, 0.7f, 0.3f, 0.7f) + 0.5f) < 1e-5,
                      "face: between lines a grinning stock face is capped by stress, a scared one stays scared", "");
                Check(Math.Abs(FaceMath.FaceMood(-1f, 0f, 0.5f, 0.1f, 0.3f, 0.7f) - 0.5f) < 1e-5
                      && FaceMath.FaceMood(-1f, 1f, 0.5f, 0.1f, 0.3f, 0.7f) == 0f
                      && Math.Abs(FaceMath.FaceMood(-1f, 0.5f, 0.5f, 0.1f, 0.3f, 0.7f) - 0.25f) < 1e-5
                      && Math.Abs(FaceMath.FaceMood(0.8f, 0f, 0.8f, 1f, 0.3f, 0.7f) + 1f) < 1e-5,
                      "face: low stress permits only neutral or happy faces, high stress holds fear between lines", "");
                float fa = 0f, sl = 0f, peak = 0f, steady = 0f;
                for (int i = 0; i < 30; i++) peak = Math.Max(peak, FaceMath.Accent(ref fa, ref sl, 1f, 0.01f));
                for (int i = 0; i < 400; i++) steady = FaceMath.Accent(ref fa, ref sl, 1f, 0.01f);
                Check(peak > 0.5f && steady < 0.05f && FaceMath.ListenerNod(0.25f, 0.5f) > 0.99f && FaceMath.ListenerNod(0.6f, 0.5f) == 0f
                      && FaceMath.ListenerNod(-0.1f, 0.5f) == 0f,
                      "head nod: on a louder syllable, not on a steady voice. A listener nods once", peak + " / " + steady);
            }
            Func<double, bool> jawAt = deg => MouthMath.StockJaw(0f, 0f, (float)Math.Sin(deg * Math.PI / 360), (float)Math.Cos(deg * Math.PI / 360));
            Check(jawAt(71.6) && jawAt(82) && jawAt(73 + 40) && MouthMath.StockJaw(0f, 0f, -0.59447f, -0.80411f) && !jawAt(0) && !jawAt(180)
                  && !MouthMath.StockJaw(0f, 0f, 0f, 0f) && !MouthMath.StockJaw(0.6f, 0f, 0f, 0.8f),
                  "mouth: the jaw of KSP is known, also while it screams, and another one is not", null);
            Near(MouthMath.Rms(new float[] { 1f, -1f, 1f, -1f }), 1.0, 1e-6, "mouth: Rms of a full-scale square is 1");
            Near(MouthMath.Rms(new float[] { 3f, 4f }), Math.Sqrt(12.5), 1e-5, "mouth: Rms of 3, 4");
            Check(MouthMath.Rms(null) == 0f && MouthMath.Rms(new float[0]) == 0f && MouthMath.Rms(new float[] { 1f }, 0) == 0f,
                  "mouth: Rms of null, empty and n=0 is 0", null);
            Near(MouthMath.Rms(new float[] { 2f, 2f, 100f }, 2), 2.0, 1e-6, "mouth: Rms uses only the first n samples");
            Check(!float.IsNaN(MouthMath.Rms(new float[] { float.NaN, 1f })), "mouth: Rms ignores NaN samples", null);
            {
                float env = 0f;
                for (int i = 0; i < 100; i++) env = MouthMath.Follow(env, 1f, 0.01f, 0.03f, 0.10f);
                bool up = env > 0.99f && env <= 1f;
                float afterAttack = MouthMath.Follow(0f, 1f, 0.03f, 0.03f, 0.10f);
                for (int i = 0; i < 200; i++) env = MouthMath.Follow(env, 0f, 0.01f, 0.03f, 0.10f);
                Check(up && env < 0.01f && env >= 0f, "mouth: Follow converges up (attack) and down (release)", "env " + env.ToString("0.0000"));
                Near(afterAttack, 1 - Math.Exp(-1), 1e-5, "mouth: Follow covers 63 % of a step in one attack time");
                Check(MouthMath.Follow(0.5f, 1f, 0f, 0.03f, 0.1f) == 0.5f && MouthMath.Follow(float.NaN, 0f, 0.01f, 0.03f, 0.1f) == 0f,
                      "mouth: Follow keeps the value for dt 0 and resets NaN", null);
            }
            Check(MouthMath.Open(10f, 0.02f, 6f) == 1f && MouthMath.Open(0.01f, 0.02f, 6f) == 0f && MouthMath.Open(float.NaN, 0.02f, 6f) == 0f
                  && MouthMath.Open(-1f, 0.02f, 6f) == 0f, "mouth: Open clamps to 0..1 and gates", null);
            Near(MouthMath.Open(0.1f, 0.02f, 6f), 0.48, 1e-5, "mouth: Open is linear above the gate");
            {
                bool inRange = true; float mn = 1f, mx = 0f;
                foreach (uint seed in new uint[] { 0u, 1u, 12345u, 0xFFFFFFFFu })
                    for (int i = 0; i < 20000; i++)
                    {
                        float v = MouthMath.Flap(i * 0.0005f, seed);
                        if (v < 0f || v > 1f || float.IsNaN(v)) inRange = false;
                        mn = Math.Min(mn, v); mx = Math.Max(mx, v);
                    }
                Check(inRange && mn < 0.05f && mx > 0.5f, "mouth: Flap stays in 0..1 and opens and closes", mn.ToString("0.00") + ".." + mx.ToString("0.00"));
                Check(MouthMath.Flap(float.NaN, 1u) == 0f && MouthMath.FlapHz(0u) >= 6f && MouthMath.FlapHz(999u) <= 8f, "mouth: Flap NaN gives 0, rate 6..8 Hz", null);
                Check(!MouthMath.RefWarm(9, 1f, 10, 0.3f) && !MouthMath.RefWarm(10, 0.29f, 10, 0.3f) && MouthMath.RefWarm(10, 0.3f, 10, 0.3f)
                      && !MouthMath.RefWarm(50, float.NaN, 10, 0.3f), "mouth: closed reference tracked only after 10 frames and 0.3 s", null);
                Check(MouthMath.DecayAlpha(0f, 20f) == 0f && MouthMath.DecayAlpha(float.NaN, 20f) == 0f && MouthMath.DecayAlpha(0.02f, 0f) == 1f,
                      "mouth: DecayAlpha guards", null);
                {
                    // closed reference relax: 20 s time constant, about 63 % of the way after 20 s of 50 fps frames
                    double x = 0.0;
                    for (int i = 0; i < 1000; i++) x += (1.0 - x) * MouthMath.DecayAlpha(0.02f, 20f);
                    Near(x, 1.0 - Math.Exp(-1.0), 1e-3, "mouth: closed reference relaxes with a 20 s time constant");
                }
                Check(MouthMath.AxisIndex(0f) == 0 && MouthMath.AxisIndex(1.2f) == 1 && MouthMath.AxisIndex(2f) == 2 && MouthMath.AxisIndex(7f) == 2
                      && MouthMath.AxisIndex(float.NaN) == 2, "mouth: AxisIndex 0, 1, else 2", null);
            }

            // ---- Settings: new sliders and mouth tuning ----
            {
                Tuning d = new Tuning();
                Tuning s = new Tuning();
                s.Sanitize();
                Check(s.tQuiet == d.tQuiet && s.intercomInterval == d.intercomInterval && s.mouthOpenDeg == 18f && s.mouthAxis == 2f
                      && s.mouthInvert == 0f && s.mouthGain == 6f && s.mouthGate == 0.02f && s.mouthAttack == 0.03f && s.mouthRelease == 0.10f
                      && s.blackoutIntercomMaxStress == 0.9f && s.blackoutIntercomFirst == 4f && s.blackoutIntercomGap == 30f,
                      "settings: defaults survive Sanitize (tQuiet " + d.tQuiet + ", intercomInterval " + d.intercomInterval + ", mouth and blackout tuning)", null);
                Tuning lo = new Tuning(); lo.tQuiet = 1f; lo.intercomInterval = 2f; lo.Sanitize();
                Tuning hi = new Tuning(); hi.tQuiet = 5000f; hi.intercomInterval = 99999f; hi.Sanitize();
                Check(lo.tQuiet == 5f && hi.tQuiet == 1800f, "settings: Sanitize clamps tQuiet to 5..1800", lo.tQuiet + " / " + hi.tQuiet);
                Check(lo.intercomInterval == 10f && hi.intercomInterval == 3600f, "settings: Sanitize clamps intercomInterval to 10..3600", lo.intercomInterval + " / " + hi.intercomInterval);
                Tuning ax = new Tuning(); ax.mouthAxis = 0.6f; ax.mouthInvert = 0.7f; ax.Sanitize();
                Tuning ax2 = new Tuning(); ax2.mouthAxis = 1.4f; ax2.mouthInvert = 0.3f; ax2.Sanitize();
                Tuning ax3 = new Tuning(); ax3.mouthAxis = 7f; ax3.mouthInvert = 5f; ax3.Sanitize();
                Check(ax.mouthAxis == 1f && ax2.mouthAxis == 1f && ax3.mouthAxis == 2f, "settings: mouthAxis rounds and clamps to 0..2", ax.mouthAxis + " " + ax2.mouthAxis + " " + ax3.mouthAxis);
                Check(ax.mouthInvert == 1f && ax2.mouthInvert == 0f && ax3.mouthInvert == 1f, "settings: mouthInvert snaps to 0 or 1", ax.mouthInvert + " " + ax2.mouthInvert + " " + ax3.mouthInvert);
                Tuning neg = new Tuning(); neg.mouthGain = -3f; neg.blackoutIntercomGap = float.NaN; neg.Sanitize();
                Check(neg.mouthGain == 6f && neg.blackoutIntercomGap == 30f, "settings: negative or NaN new tuning floats reset to the default", null);
                Settings st = new Settings();
                Check(st.mouthAnimation && !st.mouthDebug, "settings: mouthAnimation on, mouthDebug off by default", null);
            }

            // ---- probe callouts, say again, milestones, rover moments, data beeps ----
            {
                Check(ProbeRules.CalloutMcAllowed(0.1, 0.35f, 30f, 20f), "v6: callout MC answer when the roll and the gap allow it", null);
                Check(!ProbeRules.CalloutMcAllowed(0.1, 0.35f, 10f, 20f), "v6: no callout MC answer inside the gap", null);
                Check(!ProbeRules.CalloutMcAllowed(0.5, 0.35f, 30f, 20f), "v6: no callout MC answer above the chance", null);
                Check(ProbeRules.SayAgainDue(0.2f, true, 0.35f, 0.1, 0.35f, 200f, 120f), "v6: say again on a weak link", null);
                Check(!ProbeRules.SayAgainDue(0.5f, true, 0.35f, 0.1, 0.35f, 200f, 120f), "v6: no say again on a good link", null);
                Check(!ProbeRules.SayAgainDue(0.2f, false, 0.35f, 0.1, 0.35f, 200f, 120f), "v6: no say again without a link", null);
                Check(!ProbeRules.SayAgainDue(0.2f, true, 0.35f, 0.1, 0.35f, 60f, 120f), "v6: no say again inside the cooldown", null);
                Check(!ProbeRules.SayAgainDue(float.NaN, true, 0.35f, 0.1, 0.35f, 200f, 120f), "v6: no say again on a NaN signal", null);
                Check(ProbeRules.RepeatMood("proud") == "offended" && ProbeRules.RepeatMood("bored") == "offended"
                      && ProbeRules.RepeatMood("scared") == "scared" && ProbeRules.RepeatMood(null) == "happy", "v6: RepeatMood", null);
                Check(ProbeRules.MissionDay(0, ProbeRules.KerbinDay) == 1 && ProbeRules.MissionDay(6 * 3600.0 - 1, ProbeRules.KerbinDay) == 1
                      && ProbeRules.MissionDay(6 * 3600.0, ProbeRules.KerbinDay) == 2 && ProbeRules.MissionDay(24 * 3600.0, ProbeRules.EarthDay) == 2
                      && ProbeRules.MissionDay(double.NaN, ProbeRules.KerbinDay) == 1, "v6: MissionDay with Kerbin and Earth days", null);
                // JNSQ with Kronometer: 12 h days, so 13 Kerbin days of MET is day 7
                Check(ProbeRules.MissionDay(13 * 6 * 3600.0, 12 * 3600.0) == 7 && ProbeRules.MissionDay(13 * 6 * 3600.0, double.NaN) == 14
                      && ProbeRules.MissionDay(100, 0) == 1, "MissionDay with a modded day length and a broken one", null);
                Check(SubtitleSlots.FlightValues(25 * 3600.0, 12 * 3600.0, null, null, double.NaN)["day"] == "3", "the {day} slot uses the game day length", null);
                Check(ProbeRules.BeepSubtitle("scared") == "[beeps nervously]" && PhraseTable.ProbeSubtitleOk(ProbeRules.DataSubtitle),
                      "v6: mood subtitle and data subtitle have the short form", null);

                double day = 6 * 3600.0;
                ProbeMilestones ms = new ProbeMilestones();
                Check(ms.Update("a", 2.5 * day, ProbeRules.KerbinDay, false, false, "Kerbin") == null, "v6: first sight of a vessel replays nothing", null);
                Check(ms.Update("a", 3 * day, ProbeRules.KerbinDay, false, false, "Kerbin") == null, "v6: day 1 passed before first sight stays quiet", null);
                Check(ms.Update("a", 10 * day, ProbeRules.KerbinDay, false, false, "Kerbin") == "day10", "v6: day 10 milestone", null);
                Check(ms.Update("a", 10.5 * day, ProbeRules.KerbinDay, false, false, "Kerbin") == null, "v6: a milestone plays once", null);
                Check(ms.Update("a", 10.6 * day, ProbeRules.KerbinDay, true, false, "Kerbin") == "orbit" && ms.Update("a", 10.7 * day, ProbeRules.KerbinDay, true, false, "Kerbin") == null,
                      "v6: first orbit of a body once", null);
                Check(ms.Update("a", 10.8 * day, ProbeRules.KerbinDay, true, false, "Mun") == "orbit", "v6: first orbit of another body", null);
                Check(ms.Update("a", 400 * day, ProbeRules.KerbinDay, true, false, "Mun") == "day365", "v6: several days at once give only the highest", null);
                Check(ms.Update("a", 401 * day, ProbeRules.KerbinDay, true, false, "Mun") == null, "v6: the skipped day 100 is marked done", null);
                Check(ms.TakeLanding("a", "Mun") && !ms.TakeLanding("a", "Mun") && ms.TakeLanding("a", "Minmus"), "v6: first landing per body once", null);
                ProbeMilestones ms2 = new ProbeMilestones();
                ms2.Update("b", 0.5 * day, ProbeRules.KerbinDay, false, true, "Kerbin");
                Check(!ms2.TakeLanding("b", "Kerbin") && ms2.Update("b", 1.2 * day, ProbeRules.KerbinDay, false, true, "Kerbin") == "day1",
                      "v6: landed at first sight is no first landing, day 1 still plays", null);
                Check(ms2.Update(null, day, ProbeRules.KerbinDay, false, false, "Kerbin") == null && !ms2.TakeLanding("", "Kerbin"), "v6: no vessel id, no milestone", null);

                DataBeeps db = new DataBeeps();
                bool first;
                int beeps = 0, firsts = 0;
                for (int i = 0; i < 400; i++) if (db.Update(0.5f, true, 12f, 4, out first)) { beeps++; if (first) firsts++; }
                Check(beeps == 4 && firsts == 1, "v6: data beeps at most max per send, one first", beeps + " beeps, " + firsts + " first");
                Check(!db.Update(0.5f, false, 12f, 4, out first) && db.Update(0.5f, true, 12f, 4, out first) && first,
                      "v6: a new send starts with a first beep", null);
            }

            // ---- PhraseScene.LinesFor: body variants and the generic fallback ----
            {
                List<string> e = new List<string>();
                PhraseTable bt = PhraseTable.Parse(new List<string> {
                    "clip_key\tevent\tseverity\tband\trole\tscene\tseq\tgender\tphase\tcause\tspanish\tbody\tenglish",
                    "v_1\tchatter\tchatter\tcalm\tmc\tv\t1\tm\tcalm\tany\tQue tal la vista\t\tHow's the view",
                    "v_2__kerbin\tchatter\tchatter\tcalm\tcrew\tv\t2\tboth\tcalm\tany\tVeo nibreK\tkerbin\tI see Kerbin",
                    "v_2__mun\tchatter\tchatter\tcalm\tcrew\tv\t2\tboth\tcalm\tany\tVeo la nuM\tmun\tI see the Mun",
                    "v_2__generic\tchatter\tchatter\tcalm\tcrew\tv\t2\tboth\tcalm\tany\tVeo el planeta\tgeneric\tI see the planet" }, e);
                PhraseScene sc = bt.Scenes.Count == 1 ? bt.Scenes[0] : null;
                Check(e.Count == 0 && sc != null && sc.HasBody && sc.Bodies.Count == 3 && sc.Lines.Count == 2,
                      "body: variants of one seq form one scene with 2 lines", e.Count + " errors");
                if (sc != null)
                {
                    List<PhraseEntry> mun = sc.LinesFor("mun"), duna = sc.LinesFor("duna"), none = sc.LinesFor(null);
                    Check(mun.Count == 2 && mun[0].ClipKey == "v_1" && mun[1].ClipKey == "v_2__mun", "body: LinesFor(mun) gives the plain line and the Mun variant", null);
                    Check(duna.Count == 2 && duna[1].ClipKey == "v_2__generic", "body: LinesFor of a body without a variant falls back to generic", duna.Count > 1 ? duna[1].ClipKey : "-");
                    Check(none.Count == 2 && none[1].ClipKey == "v_2__generic" && sc.Lines[1].ClipKey == "v_2__generic",
                          "body: LinesFor(null) and Lines are the generic version", null);
                    Check(sc.Phase == "idle" && bt.ScenesFor("chatter", "calm", "orbit", "spin").Count == 1 && bt.ScenesFor("chatter", "calm", "launch", null).Count == 0,
                          "body: scene phase idle plays in orbit, not in launch", null);
                }
            }
        }
    }
}
