"""Trains the neural net in Assets/Scripts/AI/BattleNet.cs on battles from "lab record".

    python Net/train.py            learns, and saves the weights to Net/weights.bin
    python Net/train.py export     writes them into Assets/Scripts/AI/BattleNet.Weights.cs

The net is the same as in BattleNet.cs: change both together.
"""
import base64
import csv
import sys
import time
from pathlib import Path

import numpy as np
import torch
from torch import nn

FOLDER = Path(__file__).parent
SCRIPT = FOLDER.parents[2] / "Assets/Scripts/AI/BattleNet.Weights.cs"
STACK_INPUTS, HERO_INPUTS, HIDDEN = 36, 9, 32
MOST_STACKS = 12  # Per army. The few boards with more are left out
EPOCHS, BATCH = 14, 2048


class BattleNet(nn.Module):
    def __init__(self):
        super().__init__()
        self.stack = nn.Linear(STACK_INPUTS, HIDDEN)
        self.army = nn.Linear(2 * (HIDDEN + HERO_INPUTS), HIDDEN)
        self.output = nn.Linear(HIDDEN, 1, bias=False)
        self.power = nn.Parameter(torch.tensor([2.0]))

    def add_up(self, stacks, mask, hero):
        return torch.cat([(torch.relu(self.stack(stacks)) * mask.unsqueeze(-1)).sum(1), hero], 1)

    def compare(self, own, enemy):
        return self.output(torch.relu(self.army(torch.cat([own, enemy], 1)))).squeeze(1)

    def forward(self, own, own_mask, own_hero, enemy, enemy_mask, enemy_hero, ratio):
        a, b = self.add_up(own, own_mask, own_hero), self.add_up(enemy, enemy_mask, enemy_hero)
        return self.power * ratio + self.compare(a, b) - self.compare(b, a)

    def to_bytes(self):
        parts = [self.stack.weight, self.stack.bias, self.army.weight, self.army.bias, self.output.weight, self.power]
        return np.concatenate([p.detach().numpy().astype("<f4").ravel() for p in parts]).tobytes()


class Boards:
    """All boards in Net/Data."""

    def __init__(self):
        width = 2 + 3 + 2 * HERO_INPUTS
        names = sorted(path.name[:-len("-positions.bin")] for path in (FOLDER / "Data").glob("*-positions.bin"))
        rows = np.concatenate([np.fromfile(FOLDER / "Data" / f"{name}-positions.bin", "<f4").reshape(-1, width) for name in names])
        self.stacks = np.concatenate([np.fromfile(FOLDER / "Data" / f"{name}-stacks.bin", "<f2").reshape(-1, STACK_INPUTS) for name in names])
        print(f"Recordings: {', '.join(names)}")
        self.battle, self.score = rows[:, 0].astype(int), rows[:, 1]
        self.own, self.enemy, self.ratio = rows[:, 2].astype(int), rows[:, 3].astype(int), rows[:, 4]
        self.heroes = rows[:, 5:]
        self.start = np.concatenate([[0], np.cumsum(self.own + self.enemy)[:-1]])
        assert self.own.sum() + self.enemy.sum() == len(self.stacks)
        self.fits = (self.own <= MOST_STACKS) & (self.enemy <= MOST_STACKS)

    def get(self, rows):
        def army(start, count):
            places = start[:, None] + np.arange(MOST_STACKS)
            mask = np.arange(MOST_STACKS) < count[:, None]
            return torch.from_numpy(self.stacks[np.where(mask, places, 0)].astype("f4")), torch.from_numpy(mask.astype("f4"))

        heroes = torch.from_numpy(self.heroes[rows])
        own, own_mask = army(self.start[rows], self.own[rows])
        enemy, enemy_mask = army(self.start[rows] + self.own[rows], self.enemy[rows])
        inputs = own, own_mask, heroes[:, :HERO_INPUTS], enemy, enemy_mask, heroes[:, HERO_INPUTS:], torch.from_numpy(self.ratio[rows])
        return inputs, torch.from_numpy(self.score[rows])


def test(net, boards, rows):
    """Loss and share of right guesses of the net, and of the power ratio alone."""
    net.eval()
    with torch.no_grad():
        logits = torch.cat([net(*boards.get(part)[0]) for part in np.array_split(rows, max(1, len(rows) // 8192))]).numpy()
    score, ratio = boards.score[rows], boards.ratio[rows]
    decided = score != 0.5

    def loss(z):
        return float(np.mean(np.logaddexp(0, z) - score * z))

    simple = min(loss(k * ratio) for k in np.linspace(0.5, 8, 31))
    right = lambda z: float(np.mean((z > 0)[decided] == (score > 0.5)[decided]))
    return loss(logits), right(logits), simple, right(ratio)


def train():
    torch.manual_seed(1)
    torch.set_num_threads(8)
    random = np.random.default_rng(1)
    boards = Boards()
    # Whole battles are set aside for the exam, since boards of one battle resemble each other. Five in a row, because
    # "lab record" goes through the kinds of battles in turns of five
    is_exam = boards.battle // 5 % 10 == 0
    rows, exam = np.flatnonzero(boards.fits & ~is_exam), np.flatnonzero(boards.fits & is_exam)
    print(f"{len(rows)} boards to learn from, {len(exam)} for the exam")
    net = BattleNet()
    steps = EPOCHS * (len(rows) // BATCH)
    optimizer = torch.optim.AdamW(net.parameters(), lr=3e-3, weight_decay=1e-3)
    schedule = torch.optim.lr_scheduler.OneCycleLR(optimizer, 4e-3, total_steps=steps + 1)
    history, best = [], float("inf")
    for epoch in range(EPOCHS):
        started, total = time.time(), 0.0
        net.train()
        random.shuffle(rows)
        for i in range(len(rows) // BATCH):
            inputs, score = boards.get(rows[i * BATCH:(i + 1) * BATCH])
            loss = nn.functional.binary_cross_entropy_with_logits(net(*inputs), score)
            optimizer.zero_grad()
            loss.backward()
            optimizer.step()
            schedule.step()
            total += loss.item()
        exam_loss, right, simple_loss, simple_right = test(net, boards, exam)
        history.append([epoch + 1, total / (len(rows) // BATCH), exam_loss, right, simple_loss, simple_right])
        print(f"round {epoch + 1}: loss {history[-1][1]:.4f}, exam {exam_loss:.4f} ({right:.1%} right); power alone {simple_loss:.4f} ({simple_right:.1%}), {time.time() - started:.0f} s", flush=True)
        if exam_loss < best:
            best = exam_loss
            (FOLDER / "weights.bin").write_bytes(net.to_bytes())
    with open(FOLDER.parent / "Results" / "net-training.csv", "w", newline="") as file:
        csv.writer(file).writerows([["round", "loss", "exam_loss", "exam_right", "power_loss", "power_right"]] + history)


def export():
    text = base64.b64encode((FOLDER / "weights.bin").read_bytes()).decode()
    lines = " +\n".join(f'            "{text[i:i + 160]}"' for i in range(0, len(text), 160))
    SCRIPT.write_text("namespace HommClone.AI\n{\n    // Written by Tools/BattleLab/Net/train.py\n    public static partial class BattleNet\n    {\n"
                      f"        private static string GetWeightText() =>\n{lines};\n    }}\n}}\n", encoding="utf-8", newline="\n")
    print(f"Wrote {SCRIPT}")


if __name__ == "__main__":
    export() if sys.argv[1:] == ["export"] else train()
