"""牌表泄漏审计只按可核对的身份链接折回重印，保留原牌表和既有分区。"""
import copy
import contextlib
import io
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import deck_partition as dp  # noqa: E402
from league import deck_partition_audit as audit  # noqa: E402
from league_case import LeagueCase  # noqa: E402


def _facts():
    return [
        {"id": "A", "dbf": 1, "name": "First", "tags": [[321, 1], [202, 5]]},
        {"id": "CORE_A", "dbf": 2, "name": "First", "tags": [[321, 1], [202, 5], [858, 1]]},
        {"id": "B", "dbf": 3, "name": "Second", "tags": [[321, 1], [202, 4]]},
    ]


def _draft():
    versions = [{"deck_id": key, "cards": [[cid, 2], ["B", 2]]}
                for key, cid in (("left", "A"), ("right", "CORE_A"))]
    pool = {"archetypes": [{"card_class": "MAGE", "slug": "sample", "versions": versions}]}
    doc = dp.run(pool, blind=0, validation=0).doc
    doc["families"][1]["split"] = "blind"
    return pool, doc


class DeckPartitionAuditTests(LeagueCase):
    def test_identical_after_merge_across_splits(self):
        pool, doc = _draft()
        before = copy.deepcopy(doc)
        report = audit.audit_partition(pool, doc, _facts())
        self.assertEqual(doc, before)
        self.assertEqual(report["reprints"], {"CORE_A": "A"})
        self.assertEqual(report["raw_cross_split"], [])
        self.assertEqual(len(report["cross_split"]), 1)
        pair = report["cross_split"][0]
        self.assertEqual(set(pair["decks"]), {"left", "right"})
        self.assertEqual(pair["similarity"], 1)
        self.assertFalse(report["ok"])

    def test_near_match_at_threshold_counts_even_when_not_identical(self):
        pool, doc = _draft()
        pool["archetypes"][0]["versions"][1]["cards"][1][1] = 1
        right = next(m for f in doc["families"] for m in f["members"] if m["deck"] == "right")
        right["cards"] = [["B", 1], ["CORE_A", 2]]
        report = audit.audit_partition(pool, doc, _facts(), threshold=0.75)
        self.assertEqual(report["cross_split"][0]["similarity"], 0.75)
        self.assertTrue(audit.audit_partition(pool, doc, _facts(), threshold=0.76)["ok"])

    def test_same_split_separate_families_is_a_partition_gap(self):
        pool, doc = _draft()
        for family in doc["families"]:
            family["split"] = "train"
        report = audit.audit_partition(pool, doc, _facts())
        self.assertEqual(report["cross_split"], [])
        self.assertEqual(len(report["cross_family"]), 1)
        self.assertFalse(report["ok"])

    def test_prefix_or_same_name_alone_never_proves_identity(self):
        pool, doc = _draft()
        for change in ({"tags": [[321, 1], [202, 5]]}, {"name": "Different"},
                       {"tags": [[202, 5], [858, 1]]}, {"tags": [[321, 1], [202, 4], [858, 1]]},
                       {"originalId": "B", "originalDbf": 3}):
            with self.subTest(change=change):
                rows = _facts()
                rows[1].update(change)
                report = audit.audit_partition(pool, doc, rows)
                self.assertFalse(report["ok"])
                self.assertEqual(report["reprints"], {})
                self.assertIn(["A", "CORE_A"], report["unresolved"])
                if "originalId" in change:
                    self.assertIn(["B", "CORE_A"], report["unresolved"])

    def test_two_sources_agree_without_a_prefix(self):
        rows = _facts()
        rows[1].update(id="X", originalId="A", originalDbf=1)
        self.assertEqual(audit._identity_links({"A", "B", "X"}, rows), ({"X": "A"}, []))

    def test_draft_membership_and_counts_checked_against_source(self):
        for issue in ("missing", "duplicate", "changed"):
            with self.subTest(issue=issue):
                pool, doc = _draft()
                family = doc["families"][0]
                if issue == "missing":
                    doc["families"].pop()
                elif issue == "duplicate":
                    family["members"] *= 2
                else:
                    family["members"][0]["cards"][0][1] += 1
                with self.assertRaisesRegex(ValueError, "left|right"):
                    audit.audit_partition(pool, doc, _facts())

    def test_repository_candidates_have_explicit_links(self):
        pool = json.loads((dp.ROOT / dp.DEFAULT_META).read_text(encoding="utf-8"))
        doc = json.loads((dp.ROOT / dp.DEFAULT_OUT).read_text(encoding="utf-8"))
        report = audit.audit_partition(pool, doc, audit.fact_rows())
        pairs = next(g["pairs"] for g in doc["gaps"] if g["kind"] == "reprint_candidates")
        self.assertTrue(pairs)
        self.assertEqual(report["unresolved"], [])
        for original, reprint in pairs:
            self.assertEqual(report["reprints"][reprint], original)


class DeckPartitionRepairTests(LeagueCase):
    def test_prior_training_and_validation_take_precedence(self):
        for prior in ("train", "validation"):
            with self.subTest(prior=prior):
                pool, doc = _draft()
                doc["families"][0]["split"] = prior
                before = copy.deepcopy(doc)
                fixed = audit.repair_partition(pool, doc, _facts())
                self.assertEqual(doc, before)
                self.assertEqual(len(fixed["families"]), 1)
                self.assertEqual(fixed["families"][0]["split"], prior)
                self.assertTrue(audit.audit_partition(pool, fixed, _facts())["ok"])
                self.assertEqual(fixed["status"], "draft")
                self.assertEqual(fixed["provenance"]["blind_status"], "candidate")
                self.assertTrue(fixed["provenance"]["cold_start_only"])

    def test_explicit_exposures_apply_to_the_entire_family(self):
        pool, doc = _draft()
        for family in doc["families"]:
            family["split"] = "blind"
        pool["archetypes"][0]["versions"][0]["code"] = "test-code"
        alias = dp.deck_key({"code": "test-code"})
        for kwargs, split in (({}, "blind"), ({"diagnostic": [alias]}, "validation"),
                              ({"trained": ["right"], "diagnostic": [alias]}, "train")):
            with self.subTest(kwargs=kwargs):
                fixed = audit.repair_partition(pool, doc, _facts(), **kwargs)
                self.assertEqual([f["split"] for f in fixed["families"]], [split])
        with self.assertRaisesRegex(ValueError, "missing"):
            audit.repair_partition(pool, doc, _facts(), trained=["missing"])

    def test_cannot_split_a_preexisting_family_or_guess_a_reprint(self):
        pool, doc = _draft()
        facts = _facts()
        facts[1]["tags"].pop()
        with self.assertRaisesRegex(ValueError, "CORE_A"):
            audit.repair_partition(pool, doc, facts)
        pool["archetypes"][0]["versions"][1]["cards"] = [["B", 4]]
        single = dp.run(pool, threshold=0.3).doc
        self.assertEqual(len(single["families"]), 1)
        with self.assertRaisesRegex(ValueError, "家族"):
            audit.repair_partition(pool, single, facts)

    def test_repo_repair_preserves_eligible_blind_and_is_reproducible(self):
        doc = json.loads((dp.ROOT / dp.DEFAULT_OUT).read_text(encoding="utf-8"))
        pool = json.loads((dp.ROOT / dp.DEFAULT_META).read_text(encoding="utf-8"))
        path = self.tmp_path / "candidate.json"
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(audit.main(["--repair-out", str(path)]), 0)
            first = path.read_bytes()
            self.assertEqual(audit.main(["--repair-out", str(path)]), 1)
            self.assertEqual(path.read_bytes(), first)
        fixed = audit.repair_partition(pool, doc, audit.fact_rows())
        self.assertEqual(first, dp.dumps(fixed).encode("utf-8"))
        old = {m["deck"]: f["split"] for f in doc["families"] for m in f["members"]}
        new = {m["deck"]: f["split"] for f in fixed["families"] for m in f["members"]}
        self.assertEqual(old.keys(), new.keys())
        self.assertIn("blind", new.values())
        for key, split in new.items():
            self.assertLessEqual(dp.SPLITS.index(split), dp.SPLITS.index(old[key]), key)
        for key in ("f83b7bd5a407", "48da38ea33ca", "7ab521fada72", "cc2300ba092d", "c25ba1e25eb2"):
            self.assertNotEqual(new[key], "blind", key)
        report = audit.audit_partition(pool, fixed, audit.fact_rows())
        self.assertTrue(report["ok"], report)
