# Battle Lab

Plays the game's battles outside Unity, thousands per minute, to measure the battle AI and the creatures. It compiles the game's own
rules and AI from `Assets/Scripts`, so there is no second copy of the rules to keep up to date.

Needs the .NET 9 SDK. Run it from a terminal in this folder; `lab` alone lists every option.

| Command | What it does |
|---|---|
| `.\lab match current dark-magic` | One AI against another in mirror matches, each played twice with sides swapped |
| `.\lab duels` | Troop vs troop: finds the numbers at which each pair of creatures is even, then the power that explains them best |
| `.\lab armies` | Random armies against each other: finds the power that predicts the winners best, and tests it on new battles |
| `.\lab check heroes=1` | Whether that power also holds with heroes, in balanced battles (`balanced=1`) or with a deeper search (`depth=3`) |
| `.\lab tune` | Looks for better values of the AI's weights, about 2 minutes per round. Try them with `.\lab match current+tuned current` |
| `.\lab record name=third seed=3` | Plays battles for the neural net to learn from, into `Net/Data` (about 700 MB per 60,000 battles, not in git) |
| `.\lab freeze smarter-waits note="..."` | Keeps a copy of today's AI in `Versions`. With a commit at the end it copies the AI from that commit |
| `.\lab ladder` | Every frozen version against every other. Only plays pairs that have not met yet |
| `.\lab speed` | Time and memory of one decision, for every frozen version |
| `.\lab report` | Puts all of it into graphs: `Results/report.html` |

`match` can play other kinds of battles with `battles=`: `shooters`, `guarded`, `fragile`, `sturdy`, `rush`, `siege`, `single`, `melee`, `factions`, or
`all` of them in turn (see `Lab/Matchups.cs`). `any`, the usual one, is a mirror match of random creatures. Every kind plays each board twice with
the AIs swapped, so the armies need not be equal.

An AI can have its own depth (`current@4`), and any number of `MinimaxSettings` can be set for one match: `current@6+maxActions:150000` thinks about as
long as a turn in Unity, and `current+netWeight:0` plays without the neural net.

## The neural net

`Assets/Scripts/AI/BattleNet.cs` estimates who wins from the board. It is small (36 numbers per stack, 32 neurons, 32 neurons) and has a say in
the playouts only. To train it again:

1. `.\lab record name=third seed=3`: the AI plays against itself, and every board is saved with its winner.
2. `python Net/train.py`: learns from all recordings in `Net/Data`. A tenth of the battles is only used for the exam. Needs PyTorch.
3. `python Net/train.py export`: writes the weights into `BattleNet.Weights.cs`.
4. `.\lab match current+netWeight:0.5 <latest version> battles=all`: keep it only if it wins more.

A net that sees other numbers (`DescribeStack`) needs new recordings, and `train.py` has to have the same shape as `BattleNet.cs`.

## Checking a change of the AI

1. Change the scripts in `Assets/Scripts/AI`.
2. `.\lab match current <latest version> boards=2500`. 5,000 battles are accurate to about 1.5 points.
3. If it wins clearly more than half, `freeze` it, then run `ladder`, `speed` and `report`.

The AI judges creatures by `Assets/Scripts/AI/CreatureWorth.cs`. An AI name with `+armies` or `+duels` after it, like `current+armies`, uses what the Lab
measured last instead, and `+power` the Power of the creature files.

The AI's weights are the defaults of `MinimaxSettings` in `Assets/Scripts/AI/MinimaxSearchEngine.cs`. `current+tuned` uses what `tune` found last, and
`current+delayCost:3` sets a single weight. To keep tuned values, copy them from `Results/tuned-weights.json` into `MinimaxSettings`.

## How it works

- `Unity`: stand-ins for the few Unity types that the rules use.
- `Rules`: compiles the game's scripts. `LabAccess.cs` opens a few private methods to the referee.
- `Lab`: the program. `Referee` plays battles, `BoardFactory` sets them up, `Translator` lets old AI versions read today's boards.
- `Versions`: AI versions as DLLs, each with the rules it knew. An old AI ignores what it has no field for, and defends if it picks an impossible action.
- `Results`: `history.json` (ladder and speeds), `matches.csv` (every single match), `tuning.csv` and `tuned-weights.json` (the last tuning), `duels.csv` and `armies.csv` (creatures), `army-exam.csv` (how well each set of powers predicts) and `duel-pairs.csv` (every pair, in doublings of army power). The army battles themselves are not in git.

Damage and luck are averages, as in the AI's own simulation. Morale, fear and creature chances of losing a turn are rolled. In `duels`, one stack fights one
stack, so abilities that help or need other stacks do not show their worth.

In `armies`, 70% of armies come from one faction, with one upgrade of each tier; the others are mixed. Stacks of an army are worth about the same, so
that weak creatures count as much as dragons. An army's worth is the sum of its creatures' power, and the ratio of both worths gives the chance to
win; the powers are fitted to the results (logistic regression). None of this changes the game's files.

In `tune`, both AIs of a battle get every weight at random lower, the same or higher, so each battle tests all weights at once. A curve fitted to
the results shows where each weight is best, and it only moves if the gain is larger than its error. The next round starts from there. Always check
the result with `match` and another seed.
