"""winrates(tools/league/winrates.py): 从每局一行的表里出胜率表; 没分出胜负的格子不编数字。"""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import winrates  # noqa: E402

from league_case import LeagueCase  # noqa: E402

HEADER = ("key1\tkey2\tdeck1\tdeck2\tarchetype1\tarchetype2\tseed\tfirst\twinner\ttied\tfinished"
          "\tturns\tactions\thealth1\thealth2\terror")


def game(first, second, arch1, arch2, winner, finished=1, tied=0):
    """一局：first 是一号位的键（k 加名字），deck_id 就是名字。"""
    return "\t".join(str(x) for x in ["k" + first, "k" + second, first, second, arch1, arch2, 1, 1,
                                      winner, tied, finished, 10, 50, 0, 30, ""])


class Reading(LeagueCase):
    def test_what_is_printed_before_the_header_is_not_read(self):
        text = "container: 12 cpus\n    0 Error(s)\n\n" + HEADER + "\n" + game("A", "B", "X", "Y", 1) + "\n"
        rows = winrates.read_games(text)
        self.assertEqual([(row["key1"], row["key2"], row["winner"]) for row in rows], [("kA", "kB", "1")])

    def test_without_a_header_it_is_an_error(self):
        with self.assertRaises(ValueError):
            winrates.read_games("nothing here\n")

    def test_a_deck_without_a_deck_id_is_named_by_its_key(self):
        row = game("A", "B", "X", "Y", 1).replace("\tB\tX", "\t\tX", 1)
        _, decks = winrates.pool(winrates.read_games(HEADER + "\n" + row + "\n"))
        self.assertEqual(decks["kB"], ("Y", "kB"))


class Pairing(LeagueCase):
    def test_the_deck_that_was_seat_two_is_turned_around(self):
        pairs, _ = winrates.pool(winrates.read_games(HEADER + "\n" + game("A", "B", "X", "Y", 2) + "\n"))
        self.assertEqual(winrates.against(pairs, "kB", "kA"), [1, 0, 0, 0])
        self.assertEqual(winrates.against(pairs, "kA", "kB"), [0, 1, 0, 0])

    def test_never_played_is_none(self):
        pairs, _ = winrates.pool([])
        self.assertIsNone(winrates.against(pairs, "kA", "kB"))

    def test_an_unfinished_game_is_counted_apart_and_a_tie_is_neither(self):
        text = HEADER + "\n" + "\n".join([game("A", "B", "X", "Y", 1), game("A", "B", "X", "Y", 0, 0),
                                          game("A", "B", "X", "Y", 0, 1, 1)]) + "\n"
        pairs, _ = winrates.pool(winrates.read_games(text))
        self.assertEqual(winrates.against(pairs, "kA", "kB"), [1, 0, 1, 1])


class Tables(LeagueCase):
    def setUp(self):
        # A1、A2 属于 X，B1 属于 Y：X 对 Y 5 局赢 3；X 内部 2 局各赢一次。
        text = HEADER + "\n" + "\n".join([game("A1", "B1", "X", "Y", 1), game("A1", "B1", "X", "Y", 1),
                                          game("A1", "B1", "X", "Y", 2), game("B1", "A2", "Y", "X", 1),
                                          game("B1", "A2", "Y", "X", 2), game("A1", "A2", "X", "X", 1),
                                          game("A1", "A2", "X", "X", 2)]) + "\n"
        self.rows = winrates.read_games(text)
        self.pairs, self.decks = winrates.pool(self.rows)
        self.totals = winrates.archetype_totals(self.pairs, self.decks)

    def test_both_seats_of_an_archetype_pair_are_pooled(self):
        self.assertEqual(self.totals[("X", "Y")], [3, 2, 0, 0])
        self.assertEqual(self.totals[("Y", "X")], [2, 3, 0, 0])
        self.assertEqual(winrates.percent(self.totals[("X", "Y")]), 60.0)

    def test_the_table_cells_and_the_empty_one(self):
        table = winrates.render_archetypes(self.totals, self.decks)
        self.assertIn("| X | 50.0 | 60.0 |", table)
        self.assertIn("| Y | 40.0 | - |", table)

    def test_unfinished_games_are_named_under_the_table(self):
        rows = self.rows + winrates.read_games(HEADER + "\n" + game("A1", "B1", "X", "Y", 0, 0) + "\n")
        pairs, decks = winrates.pool(rows)
        table = winrates.render_archetypes(winrates.archetype_totals(pairs, decks), decks)
        self.assertIn("没打完的局（不算进胜率）：X 对 Y 1", table)
        self.assertIn("| X | 50.0 | 60.0 |", table)

    def test_the_list_blocks_show_games_and_turn_the_lower_triangle_around(self):
        lists = winrates.render_lists(self.pairs, self.decks)
        self.assertIn("#### X（行）对 Y（列）", lists)
        self.assertIn("| A1 | 67 (3) |", lists)
        self.assertIn("| A2 | 50 (2) |", lists)
        self.assertIn("#### X（行）对 X（列）", lists)

    def test_the_matrix_holds_both_halves(self):
        matrix = winrates.render_matrix(self.pairs, self.decks)
        lines = matrix.splitlines()
        self.assertEqual(lines[0].split("\t")[1:], ["A1", "A2", "B1"])
        self.assertEqual(lines[1].split("\t")[1:], ["", "50.0", "66.7"])
        self.assertEqual(lines[3].split("\t")[1:], ["33.3", "50.0", ""])
