using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LupinFarm.Core;
using LupinFarm.Data;
using LupinFarm.Storage;
using LupinFarm.Ui;

namespace LupinFarm.Tests
{
    /// <summary>M5 편의·밸런스 (M5_편의·밸런스 기능 정의서).</summary>
    public static class M5Tests
    {
        /// <summary>K1: 한글 자판으로 친 글자 → 두벌식 자리의 영문 키.</summary>
        public static void TestHangulKeys()
        {
            Assert.Equal("plant", HangulKeys.ToKeys("ㅔㅣ뭇"), "syllable with final consonant");
            Assert.Equal("/plant turnip A1", HangulKeys.FixLine("/ㅔㅣ뭇 셔구ㅑㅔ A1"), "whole command");
            Assert.Equal("hk", HangulKeys.ToKeys("ㅘ"), "compound vowel = two keys");
            Assert.Equal("rt", HangulKeys.ToKeys("ㄳ"), "compound final = two keys");
            Assert.Equal("ekfr", HangulKeys.ToKeys("닭"), "syllable with compound final");
            Assert.Equal("R", HangulKeys.ToKeys("ㄲ"), "double consonant = Shift");
            Assert.Equal("P", HangulKeys.ToKeys("ㅖ"), "ㅖ = Shift+p");
            Assert.Equal("/plant turnip A1", HangulKeys.FixLine("/plant turnip A1"), "English unchanged");
            Assert.Equal("/save export D:\\백업", HangulKeys.FixLine("/ㄴㅁㅍㄷ ㄷ테ㅐㄳ D:\\백업"), "export path stays as typed");
            Assert.True(HangulKeys.KeepsRawPath("/save import "), "after /save import comes a path");
            Assert.True(!HangulKeys.KeepsRawPath("/save import"), "no space yet: still the subcommand");
            Assert.True(!HangulKeys.KeepsRawPath("/plant "), "other commands convert");

            Game.New();
            Assert.Equal(LogKind.Info, Game.Kind(Game.Run("/ㅗ디ㅔ")), "/help typed with the Korean keyboard");
        }

        static string Flat(List<Seg> line)
        {
            var sb = new StringBuilder();
            foreach (var s in line) sb.Append(s.Text);
            return sb.ToString();
        }

        static List<List<Seg>> Wrap(Para p, int width)
        {
            var lines = new List<List<Seg>>();
            LogView.Wrap(p, width, lines);
            return lines;
        }

        /// <summary>K4: 낱말 사이에서 줄을 바꾸고, 긴 낱말은 글자 단위로.</summary>
        public static void TestWordWrap()
        {
            var p = new Para();
            p.Indent = 5;
            p.Add("  ⎿  ", Colors.Gray).Add("aaa bbb ccc ddd", Colors.Default);
            var lines = Wrap(p, 14);
            Assert.Equal(2, lines.Count, "two lines");
            Assert.Equal("  ⎿  aaa bbb", Flat(lines[0]), "breaks before the word that does not fit");
            Assert.Equal("     ccc ddd", Flat(lines[1]), "next line is indented");

            var q = new Para();
            q.Indent = 5;
            q.Add("  ⎿  ", Colors.Gray).Add(new string('x', 30), Colors.Default);
            lines = Wrap(q, 20);
            Assert.Equal("  ⎿  " + new string('x', 15), Flat(lines[0]), "a word longer than the line is cut");
            Assert.Equal("     " + new string('x', 15), Flat(lines[1]), "rest on the next line");

            var c = new Para();
            c.Indent = 2;
            c.Add("● ", Colors.Green).Add("up ", Colors.Green).Add("down", Colors.Red);
            lines = Wrap(c, 8);
            Assert.Equal("● up", Flat(lines[0]), "colored words wrap too");
            Assert.Equal("  down", Flat(lines[1]), "second line");
            Assert.Equal(Colors.Red, lines[1][lines[1].Count - 1].Fg, "keeps the color");

            var k = new Para();
            k.Indent = 2;
            k.Add("> ", Colors.Gray).Add("가나다 라마바", Colors.Default);
            lines = Wrap(k, 12);
            Assert.Equal("> 가나다", Flat(lines[0]), "Korean is 2 columns wide");
            Assert.Equal("  라마바", Flat(lines[1]), "Korean word moves whole");
        }

        /// <summary>K5: Tone은 로그에서만 색 조각이 되고, 폭 계산과 다른 곳의 글자에는 영향이 없다.</summary>
        public static void TestToneSegments()
        {
            var row = Joined.Row(new Pad(Tone.Good("▲ 5"), 6), "x");
            string marked = Localizer.ResolveMarked("en", row);
            Assert.Equal(7, TextWidth.Of(marked), "marks take no width");
            Assert.Equal("▲ 5   x", Localizer.Resolve("en", row), "plain text has no marks");
            var segs = Localizer.Segments(marked, Colors.Default);
            Assert.Equal(2, segs.Count, "two pieces");
            Assert.Equal("▲ 5", segs[0].Text, "colored piece");
            Assert.Equal(Colors.Green, segs[0].Fg, "good = green");
            Assert.Equal("   x", segs[1].Text, "rest");
            Assert.Equal(Colors.Default, segs[1].Fg, "back to the base color");
            Assert.Equal("x", Localizer.Resolve("en", Tone.BySign(0, "x")), "zero has no tone");
        }

        /// <summary>K11: /place sprinkler 칸 [레벨].</summary>
        public static void TestPlaceLevel()
        {
            Auto.Setup();
            Game.Ok("/buy sprinkler 2");
            Auto.S.EquipmentBox[GameState.BoxKey(3)] = 1;
            Game.Ok("/place sprinkler B2 1");
            Assert.Equal(1, Game.Plot(0, "B2").Sprinkler, "level 1 as asked");
            Game.Ok("/place sprinkler B5");
            Assert.Equal(3, Game.Plot(0, "B5").Sprinkler, "highest level by default");
            var r = Game.Run("/place sprinkler B8 2");
            Assert.Equal(LogKind.Error, Game.Kind(r), "no Lv2 in the box");
            Assert.Equal("err.no_sprinkler_lv", ((Msg)r.Logs[0].Lines[0]).Key, "says which levels are there");
            Game.Ok("/place sprinkler B8 lv1");
            Assert.Equal(1, Game.Plot(0, "B8").Sprinkler, "lv1 works too");
            Game.Err("/place sprinkler B9 4");
        }

        static SprinklerPreview Preview(string line)
        {
            var c = new CommandContext();
            c.State = Game.State;
            c.Profile = Game.Profile;
            return Commands.PreviewSprinkler(c, line);
        }

        static int Count(bool[] a)
        {
            int n = 0;
            foreach (bool b in a) if (b) n++;
            return n;
        }

        /// <summary>K9: 놓거나 올릴 수 있을 때만 범위 미리 보기.</summary>
        public static void TestSprinklerPreview()
        {
            Auto.Setup();
            Game.Ok("/buy sprinkler");
            var pv = Preview("/place sprinkler B5");
            Assert.True(pv != null, "can place");
            Assert.Equal(1, pv.Level, "box level");
            Assert.Equal(5, Count(pv.Range), "self + 4 around");
            Assert.True(Preview("/place sprinkler B5 2") == null, "no Lv2 in the box");
            Assert.True(Preview("/place sprinkler") == null, "no plot yet");
            Auto.Ripe("B6", "turnip");
            Assert.True(Preview("/place sprinkler B6") == null, "plot has a crop");
            Game.Ok("/place sprinkler B5");
            pv = Preview("/upgrade sprinkler B5");
            Assert.Equal(2, pv.Level, "next level");
            Assert.Equal(9, Count(pv.Range), "self + 8 around");
            Assert.True(Preview("/upgrade sprinkler B4") == null, "no sprinkler there");
            Assert.True(Preview("/ㅔㅣㅁㅊㄷ ㄴㅔ갸ㅜㅏㅣㄷㄱ B5") == null, "Korean keys are read too (B5 is taken now)");
            Game.Ok("/buy sprinkler");
            Assert.True(Preview("/ㅔㅣㅁㅊㄷ ㄴㅔ갸ㅜㅏㅣㄷㄱ B3") != null, "Korean keys: /place sprinkler B3");
            Auto.S.Fields[0].Open = 6;
            Assert.True(Preview("/place sprinkler B3") == null, "locked plot");
        }

        /// <summary>K6~K8: 내보내기 파일 왕복과 읽기 오류.</summary>
        public static void TestExportRoundTrip()
        {
            string dir = Path.Combine(Path.GetTempPath(), "lupin-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(dir);
                Game.New();
                Game.State.Gold = 1234;
                Game.Profile.Settings.Lang = "ko";
                Game.Profile.Fertility = 3;
                var now = new DateTime(2026, 11, 27, 16, 10, 2);
                string path = store.ExportPath("", now);
                Assert.Equal(Path.Combine(store.ExportDir, "lupin-20261127-161002.json"), path, "default name in the export folder");
                Assert.True(!store.Export(path, Game.State, Game.Profile, now.ToUniversalTime()), "new file");
                Assert.True(store.Export(path, Game.State, Game.Profile, now.ToUniversalTime()), "second time replaces");

                ExportError err;
                var f = SaveStore.ReadExport(path, out err);
                Assert.Equal(ExportError.None, err, "reads back");
                Assert.Equal(1234.0, f.Save.Gold, "same gold");
                Assert.Equal("ko", f.Profile.Settings.Lang, "settings included");
                Assert.Equal(3L, f.Profile.Fertility, "records included");
                Assert.Equal(1, store.ListExports().Count, "listed");

                Assert.Equal(Path.Combine(store.ExportDir, "mine.json"), store.ExportPath("mine", now), "relative name → export folder, .json added");
                Assert.Equal(path, store.ImportPath("lupin-20261127-161002"), "import finds .json");
                string other = Path.Combine(dir, "usb");
                Directory.CreateDirectory(other);
                Assert.Equal(Path.Combine(other, "lupin-20261127-161002.json"), store.ExportPath(other, now), "a folder gets the default name");

                string bad = Path.Combine(dir, "bad.json");
                File.WriteAllText(bad, "{}");
                SaveStore.ReadExport(bad, out err);
                Assert.Equal(ExportError.Format, err, "not an export");
                File.WriteAllText(bad, "not json");
                SaveStore.ReadExport(bad, out err);
                Assert.Equal(ExportError.Broken, err, "broken");
                File.WriteAllText(bad, "{\"Format\":\"lupin-farm-export\",\"Version\":99}");
                SaveStore.ReadExport(bad, out err);
                Assert.Equal(ExportError.Version, err, "newer version");
                SaveStore.ReadExport(Path.Combine(dir, "none.json"), out err);
                Assert.Equal(ExportError.Missing, err, "missing");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        static object Call(object o, string method, params object[] args)
        {
            var m = o.GetType().GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return m.Invoke(o, args);
        }

        static object Field(object o, string name)
        {
            return o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o);
        }

        /// <summary>K7: 화면에서 내보내고 → 바꾸고 → 가져오면 내보낸 상태로 돌아가고, 바꾼 상태는 before-import로 남는다.</summary>
        public static void TestImportFlow()
        {
            string dir = Path.Combine(Path.GetTempPath(), "lupin-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(dir);
                var s = GameState.NewRun(1, 9);
                s.Gold = 111;
                store.Save(s);
                store.SaveProfile(Profile.New());

                var app = new App(store);
                Call(app, "Execute", "/save export mine");
                Assert.True(File.Exists(Path.Combine(store.ExportDir, "mine.json")), "exported");
                ((GameState)Field(app, "state")).Gold = 999;

                Call(app, "Execute", "/save import mine");
                Assert.True(Field(app, "prompt") != null, "asks first");
                Assert.Equal(999.0, ((GameState)Field(app, "state")).Gold, "nothing changes before the answer");
                Call(app, "Choose", 0);
                Assert.Equal(111.0, ((GameState)Field(app, "state")).Gold, "imported");
                bool backup = false;
                foreach (var f in store.ListExports()) if (f.Name.StartsWith("before-import-")) backup = true;
                Assert.True(backup, "current data was exported first");

                Call(app, "Execute", "/save import mine");
                Call(app, "Choose", 1);
                Assert.Equal(111.0, ((GameState)Field(app, "state")).Gold, "No keeps the data");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        /// <summary>K6, K7: /save 하위 명령과 경로 인자.</summary>
        public static void TestSaveCommand()
        {
            Game.New();
            Assert.Equal(UiAction.SaveInfo, Game.Run("/save").Action, "/save");
            var r = Game.Run("/save export");
            Assert.Equal(UiAction.SaveExport, r.Action, "export");
            Assert.Equal("", r.Path, "default place");
            r = Game.Run("/save export D:\\my backups\\x.json");
            Assert.Equal("D:\\my backups\\x.json", r.Path, "path with spaces");
            r = Game.Run("/save import lupin.json");
            Assert.Equal(UiAction.SaveImport, r.Action, "import");
            Assert.Equal("lupin.json", r.Path, "file name");
            Game.Err("/save import");
            Game.Err("/save foo");
            r = Game.Run("/ㄴㅁㅍㄷ ㄷ테ㅐㄳ D:\\백업");
            Assert.Equal(UiAction.SaveExport, r.Action, "Korean keys → /save export");
            Assert.Equal("D:\\백업", r.Path, "Korean folder name kept");
        }

        /// <summary>K3: 넓은 창이면 구역 2개, 보는 구역이 마지막이면 이전과 마지막.</summary>
        public static void TestWideLayout()
        {
            var s = GameState.NewRun(1, 3);
            Assert.True(!FarmView.IsWide(Content.WideWidth, s), "one field: never wide");
            s.Fields.Add(FieldState.Create(6));
            s.Fields.Add(FieldState.Create(6));
            Assert.True(FarmView.IsWide(Content.WideWidth, s), "wide at 204");
            Assert.True(!FarmView.IsWide(Content.WideWidth - 1, s), "not at 203");
            Assert.Equal(0, FarmView.LeftField(210, s, 0), "field 1 + 2");
            Assert.Equal(1, FarmView.LeftField(210, s, 1), "field 2 + 3");
            Assert.Equal(1, FarmView.LeftField(210, s, 2), "last: field 2 + 3");
            Assert.Equal(2, FarmView.LeftField(150, s, 2), "narrow: just the viewed field");

            var b = new ScreenBuffer();
            b.Resize(210, 30);
            var hits = new Hits();
            FarmView.Render(b, 1, s, 2, "en", hits, 60);
            Assert.Equal(1, hits.GridField, "left grid shows field 2");
            Assert.Equal(2, hits.Grid2Field, "right grid shows field 3");
            Assert.Equal(FarmView.Grid2X, hits.Grid2.X, "second grid position");
            Assert.True(FarmView.Grid2X + Content.Cols * Sprites.Size < 210 - 32, "second grid clears the info panel");
        }

        /// <summary>K13: plant에 작물을 여러 개 적으면 제철·씨앗이 있는 앞의 작물부터 심는다.</summary>
        public static void TestSeasonalPlantRule()
        {
            Msg e;
            var r = Rules.Compile("when all empty do plant turnip corn mushroom", out e);
            Assert.True(r != null, "parses a crop list");
            Assert.Equal("turnip,corn,mushroom", string.Join(",", r.Crops.ToArray()), "crops in order");
            Assert.Equal("turnip", r.ActCrop, "first crop");
            Assert.Equal("when all empty do plant turnip corn mushroom", r.Text, "normalized");
            Assert.Equal("plant turnip corn mushroom all", r.ActionText, "title");
            r = Rules.Compile("when f1 empty do plant TURNIP turnip corn f2", out e);
            Assert.Equal("when f1 empty do plant turnip corn f2", r.Text, "duplicates dropped, field kept");
            Assert.Equal(2, r.ActField, "explicit field after the list");
            Assert.True(Rules.Compile("when f1 empty do plant turnip cron", out e) == null, "unknown word");
            Assert.Equal("rule.err.at", e.Key, "points at the word");
            Assert.Equal("rule.exp.crop_field", ((Msg)e.Args[1]).Key, "expects a crop or a field");
            Assert.True(Rules.Compile("when f1 empty do plant turnip f1 corn", out e) == null, "nothing after the field");
            Assert.Equal("rule.err.extra", e.Key, "extra word");

            Auto.Setup();
            var s = Auto.S;
            s.Farm.Controller = 3;
            s.Fields[0].Open = 5;
            s.Fields[0].Planter = true;
            Game.Ok("/unlock potato");
            Auto.Rule("when f1 empty do plant turnip potato corn");
            s.Seeds["turnip"] = 2;
            s.Seeds["potato"] = 10;
            s.Seeds["corn"] = 10;

            // 봄: 순무를 먼저, 떨어지면 감자로 이어 심는다. 옥수수는 제철이 아니다
            var rep = Engine.Advance(s, 10);
            Assert.Equal(1, rep.Runs.Count, "one run");
            Assert.Equal(2, GameState.Count(rep.Runs[0].Counts, "turnip"), "turnip first");
            Assert.Equal(3, GameState.Count(rep.Runs[0].Counts, "potato"), "then potato");
            Assert.Equal(0, GameState.Count(rep.Runs[0].Counts, "corn"), "corn waits for summer");
            Assert.Equal(10, GameState.Count(s.Seeds, "corn"), "corn seeds kept");
            var line = (Msg)Rules.RunLog(rep.Runs[0]).Lines[0];
            Assert.True(line.Args[1] is Joined, "two crops planted: seeds left per crop");

            // 여름: 같은 규칙이 옥수수를 심는다
            Clear(s);
            s.GameMinute = 7 * 1440;
            rep = Engine.Advance(s, 10);
            Assert.Equal(5, GameState.Count(rep.Runs[0].Counts, "corn"), "summer: corn");
            Assert.Equal(5, rep.Runs[0].SeedsLeft["corn"], "corn seeds left");

            // 겨울: 적은 작물 중 제철인 것이 없다
            Clear(s);
            s.GameMinute = 21 * 1440;
            rep = Engine.Advance(s, 10);
            Assert.Equal("season", rep.Runs[0].Fail, "nothing in season");
            Assert.Equal("auto.fail.season_list", Rules.FailMsg(rep.Runs[0].Rule, "season").Key, "lists each crop's seasons");

            // 온실은 계절과 상관없다: 순무 씨앗이 없으니 다음 작물(감자)
            s.Fields[0].Greenhouse = true;
            rep = Engine.Advance(s, 10);
            Assert.Equal(null, rep.Runs[0].Fail, "greenhouse plants in winter");
            Assert.Equal(5, GameState.Count(rep.Runs[0].Counts, "potato"), "out of turnip seeds: potato");
            Assert.True(Rules.RunLog(rep.Runs[0]).Lines[0] is Msg && ((Msg)Rules.RunLog(rep.Runs[0]).Lines[0]).Args[1] is int, "one crop: seeds left is a number");

            // 제철인 작물이 해금 전이면 해금을 알린다 (첫 작물이 아니면 이유에 작물을 붙인다)
            Auto.Setup();
            s = Auto.S;
            s.Farm.Controller = 3;
            s.Fields[0].Planter = true;
            s.Seeds["corn"] = 10;
            Auto.Rule("when f1 empty do plant corn strawberry");
            rep = Engine.Advance(s, 10);
            Assert.Equal("locked:strawberry", rep.Runs[0].Fail, "strawberry is the spring crop but locked");
            var m = Rules.FailMsg(rep.Runs[0].Rule, rep.Runs[0].Fail);
            Assert.Equal("auto.fail.locked", m.Key, "locked message");
            Assert.Equal("strawberry", (string)m.Args[1], "names the crop to unlock");

            // 자동완성: 작물 뒤에는 구역과 아직 안 적은 작물, 구역 뒤에는 없음
            int ts;
            string typed = "/auto add when f1 empty do plant corn ";
            var cands = Completion.Compute(typed, typed.Length, s, Game.Profile, out ts);
            var texts = new List<string>();
            foreach (var c in cands) texts.Add(c.Text);
            Assert.True(texts.Contains("f1") && texts.Contains("all") && texts.Contains("turnip"), "fields and more crops");
            Assert.True(!texts.Contains("corn"), "corn is already listed");
            string done = "/auto add when f1 empty do plant corn turnip f1 ";
            Assert.Equal(0, Completion.Compute(done, done.Length, s, Game.Profile, out ts).Count, "nothing after the field");
        }

        static void Clear(GameState s)
        {
            foreach (var p in s.Fields[0].Plots)
            {
                p.Crop = null;
                p.Growth = 0;
                p.Need = 0;
            }
        }

        static List<string> CandTexts(string typed, GameState s)
        {
            int ts;
            var texts = new List<string>();
            foreach (var c in Completion.Compute(typed, typed.Length, s, Game.Profile, out ts)) texts.Add(c.Text);
            return texts;
        }

        /// <summary>K15: buy seed에 작물을 여러 개 적으면 지금 제철인 작물을 사고, seed season은 그 작물 씨앗을 하나씩 본다.</summary>
        public static void TestSeasonSeedBuyRule()
        {
            Msg e;
            var r = Rules.Compile("when seed season < 10 do buy seed turnip corn turnip mushroom 30", out e);
            Assert.True(r != null, "parses a crop list");
            Assert.Equal("when seed season < 10 do buy seed turnip corn mushroom 30", r.Text, "normalized, duplicate dropped");
            Assert.True(r.SeedSeason, "seed season");
            Assert.Equal("turnip,corn,mushroom", string.Join(",", r.Crops.ToArray()), "crops in order");
            Assert.Equal(30, r.ActQty, "quantity");
            Assert.Equal("buy seed turnip corn mushroom 30", r.ActionText, "title");
            r = Rules.Compile("when seed turnip < 6 do buy seed turnip 30", out e);
            Assert.True(r.Crops.Count == 1 && !r.SeedSeason, "one crop as before");
            Assert.True(Rules.Compile("when seed season < 10 do sell all", out e) == null, "season needs crops in the action");
            Assert.Equal("rule.err.season", e.Key, "season error");
            Assert.True(Rules.Compile("when seed season < 10 do buy seed turnip cron 30", out e) == null, "unknown word");
            Assert.Equal("rule.exp.crop_qty", ((Msg)e.Args[1]).Key, "expects a crop or a quantity");
            Assert.True(Rules.Compile("when seed < 10 do buy seed turnip 30", out e) == null, "seed needs a crop or season");
            Assert.True(Rules.Compile("when seed season < 10 do plant turnip corn f1", out e) != null, "plant lists crops too");

            Auto.Setup();
            var s = Auto.S;
            s.Farm.Controller = 3;
            s.Farm.AutoBuyer = true;
            Game.Ok("/unlock potato");
            s.Seeds["turnip"] = 3;
            s.Seeds["potato"] = 12;
            Auto.Rule("when seed season < 10 do buy seed turnip potato corn 20");

            // 봄: 씨앗이 10 아래인 제철 작물(순무)만 산다. 감자는 넉넉하고 옥수수는 제철이 아니다
            double gold = s.Gold;
            var rep = Engine.Advance(s, 10);
            Assert.Equal(1, rep.Runs.Count, "one run");
            Assert.Equal(20, GameState.Count(rep.Runs[0].Counts, "turnip"), "turnip is low");
            Assert.Equal(0, GameState.Count(rep.Runs[0].Counts, "potato"), "potato has enough");
            Assert.Equal(0, GameState.Count(rep.Runs[0].Counts, "corn"), "corn is not in season");
            Assert.Equal(gold - 20 * Content.Crop("turnip").SeedCost, s.Gold, "paid for turnip only");
            rep = Engine.Advance(s, Content.ControllerInterval(3));
            Assert.Equal(0, rep.Runs.Count, "nothing low: the condition is false");

            // 여름: 같은 규칙이 옥수수를 산다
            s.GameMinute = 7 * 1440;
            rep = Engine.Advance(s, 10);
            Assert.Equal(20, GameState.Count(rep.Runs[0].Counts, "corn"), "summer: corn");

            // 골드가 모자라면 그 작물을 붙여 알린다
            s.Seeds["corn"] = 0;
            s.Gold = 0;
            rep = Engine.Advance(s, 10);
            Assert.Equal("no_gold:corn", rep.Runs[0].Fail, "corn not affordable");
            var m = Rules.FailMsg(rep.Runs[0].Rule, rep.Runs[0].Fail);
            Assert.Equal("auto.fail.no_gold", m.Key, "no gold message");
            Assert.Equal(NumberFormat.Gold(20 * Content.Crop("corn").SeedCost), (string)m.Args[0], "price of the corn seeds");

            // 해금 전인 제철 작물은 해금을 알린다
            Auto.Setup();
            s = Auto.S;
            s.Farm.Controller = 3;
            s.Farm.AutoBuyer = true;
            Game.Ok("/unlock potato");
            s.Seeds["potato"] = 12;
            Auto.Rule("when seed season < 10 do buy seed potato strawberry 20");
            rep = Engine.Advance(s, 10);
            Assert.Equal("locked:strawberry", rep.Runs[0].Fail, "strawberry is low but locked");

            // 자동완성: seed 뒤에 season, buy seed 작물 뒤에 아직 안 적은 작물, 개수 뒤에는 없음
            Assert.True(CandTexts("/auto add when seed ", s).Contains("season"), "season after seed");
            var texts = CandTexts("/auto add when seed season < 10 do buy seed turnip ", s);
            Assert.True(texts.Contains("corn") && !texts.Contains("turnip"), "more crops");
            Assert.Equal(0, CandTexts("/auto add when seed season < 10 do buy seed turnip 30 ", s).Count, "nothing after the quantity");
        }

        /// <summary>K14: /auto add만 치면 지금 상태로 만든 추천 규칙을 골라 넣는다.</summary>
        public static void TestRulePicker()
        {
            Auto.Setup();
            var s = Auto.S;

            // 처음 열린 작물만이면 봄 순무, 여름·가을 옥수수 (겨울 작물은 없다)
            Assert.Equal("turnip,corn", string.Join(",", Rules.SeasonPicks(s).ToArray()), "free crops by season");
            var sugs = Rules.Suggest(s);
            Assert.Equal(4, sugs.Count, "four suggestions");
            Assert.Equal("when all ready do harvest", sugs[0].Text, "harvest");
            Assert.Equal("when all empty do plant turnip corn", sugs[1].Text, "plant by season");
            int sellAt = Math.Max(10, (int)(s.StorageCapacity * Content.SuggestSellShare) / 10 * 10);
            Assert.Equal("when stock all >= " + sellAt + " do sell all", sugs[2].Text, "sell before storage fills");
            Assert.Equal("when seed season < " + Content.SuggestSeedLow + " do buy seed turnip corn " + Content.SuggestSeedBuy, sugs[3].Text, "seeds of the same crops");

            // 모두 해금하면 계절마다 칸당 이익이 가장 큰 작물
            foreach (var c in Content.Crops) if (!s.IsUnlocked(c.Id)) s.Unlocked.Add(c.Id);
            var picks = Rules.SeasonPicks(s);
            for (int season = 0; season < 4; season++)
            {
                CropDef best = null;
                foreach (var c in Content.Crops)
                    if (Content.InSeason(c, season) && (best == null || Content.PlotValue(c) > Content.PlotValue(best))) best = c;
                Assert.True(picks.Contains(best.Id), "season " + season + " pick " + best.Id);
            }
            Assert.Equal(picks.Count, new HashSet<string>(picks).Count, "no duplicates");
            foreach (var sg in Rules.Suggest(s)) Assert.True(Rules.Get(sg.Text) != null, "compiles: " + sg.Text);

            // 고르기 목록: 추천 넷 + 취소. 컨트롤러가 없으면 먼저 알린다
            var res = Game.Run("/auto add");
            Assert.True(res.Prompt != null, "shows a list");
            Assert.Equal(5, res.Prompt.Options.Count, "four rules and cancel");
            Assert.Equal("opt.cancel", res.Prompt.Options[4].Key, "last is cancel (Esc)");
            Assert.Equal("auto.no_controller", ((Msg)res.Prompt.Details[0]).Key, "no controller yet");
            Assert.Equal("auto.pick.needs", ((Msg)res.Prompt.Options[0].Args[1]).Key, "harvester needed");
            Assert.Equal(0, res.Prompt.Default, "first one selected");

            // 고르면 그 문장이 규칙으로 들어간다
            res.Prompt.OnSelect(0);
            Assert.Equal(1, s.Rules.Count, "added");
            Assert.Equal("when all ready do harvest", s.Rules[0].Text, "the suggested sentence");
            Game.Err("/auto add when all ready do harvest all");
            Assert.Equal(1, s.Rules.Count, "same rule written with the field is a duplicate");

            // 다시 열면 이미 있음, 기본 선택은 다음 것. 취소는 아무것도 넣지 않는다
            res = Game.Run("/auto add");
            Assert.Equal("auto.pick.added", ((Msg)res.Prompt.Options[0].Args[1]).Key, "already #1");
            Assert.Equal(1, res.Prompt.Default, "default moves on");
            res.Prompt.OnSelect(4);
            Assert.Equal(1, s.Rules.Count, "cancel adds nothing");

            // 장비가 있으면 바로 동작, 슬롯 줄
            s.Farm.Controller = 1;
            s.Farm.ShippingBin = true;
            res = Game.Run("/auto add");
            Assert.Equal("auto.pick.slots", ((Msg)res.Prompt.Details[0]).Key, "slots line");
            Assert.Equal("auto.pick.ready", ((Msg)res.Prompt.Options[2].Args[1]).Key, "sell works now");
        }

        /// <summary>K12: 보통 유형(하루마다)의 진행이 정의서 3장 목표 안에 든다.</summary>
        public static void TestBalancePacing()
        {
            var sim = BalanceSim.Play(1440, 110);
            Within(sim, "tool2", 1, 3);
            Within(sim, "sprinkler", 15, 30);
            Within(sim, "auto", 20, 35);
            Within(sim, "field2", 30, 50);
            Within(sim, "nw100k", 60, 100);
        }

        static void Within(BalanceSim sim, string step, int lo, int hi)
        {
            int d;
            Assert.True(sim.Reached.TryGetValue(step, out d), step + " reached");
            Assert.True(d >= lo && d <= hi, step + " on day " + d + " (target " + lo + "~" + hi + ")");
        }
    }
}
