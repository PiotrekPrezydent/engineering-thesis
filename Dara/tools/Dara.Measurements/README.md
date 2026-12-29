# Dara.Measurements

Runs the measurements of chapter 5 of the thesis and makes its tables from the raw results:

- `plans`: how often the plan of a model is right, how long planning takes and how many tokens it uses;
- `hub`: how long a group message goes from the planned moment of sending to its signal at every client;
- `analyze`: the tables and the data of the figures from the files of a finished (or interrupted) series;
- `clean`: removes the databases and the work folder of a series that will not be finished.

The program starts Dara itself (migrations, `Dara.Storage.Api`, `Dara.Api`) with databases `Dara_Measurements_<series>_*`
and a work folder in `%TEMP%\dara-measurements`, and removes both when the series is finished. It never uses the databases,
the `.env` file or the running servers of a developer.

## Before a real series

A real series needs a Release build of a clean export of the repository, because the build has to know its commit and
must not have a `.env` file next to the servers. In PowerShell, from the root of the repository:

```powershell
$work = 'C:\dara-measurements'
$commit = git rev-parse HEAD
New-Item -ItemType Directory "$work\src"
git archive --format=tar -o "$work\src.tar" $commit Dara
tar -xf "$work\src.tar" -C "$work\src"
Set-Location "$work\src\Dara"
dotnet build tools/Dara.Measurements -c Release "-p:SourceRevisionId=$commit" "-p:DaraArtifactsPath=$work\art\"
```

A database server of its own, for example a LocalDB instance:

```powershell
sqllocaldb create DaraMeasurements -s
$env:DARA_MEASUREMENTS_SQL = 'Server=(localdb)\DaraMeasurements;Integrated Security=true;TrustServerCertificate=true'
$measure = "$work\art\tools\Dara.Measurements\Release\net10.0\Dara.Measurements.exe"
```

Connect the computer to power, leave its lid open, turn off updates and close other programs. The program asks Windows not to
fall asleep while a series runs. A sleep that came anyway is in `state.json` and in the report, with the unit that was running. All series of the thesis use the same
build and the same computer.

## Quality of plans

```powershell
$env:GEMINI_API_KEY = '<key>'
& $measure plans --set prompts-60 --model google:gemini-3.5-flash-lite --model google:gemini-3.1-flash-lite --pause 6000 --out C:\repositories\engineering-thesis\thesis\data\plans
```

- `--set` names a file of `Plans/` with the prompts, the expected steps and the number of repetitions: `prompts` (20 prompts x 10
  repetitions, the default, the set used while the program was made) or `prompts-60` (60 x 3, for the final version). Commit a
  set before its series: its hash is in the settings of the series.
- Every prompt goes to both models in a random order, then the prompts of the categories B and C are executed once with each
  model. The models may have one provider.
- An OpenAI compatible server has its address after the name: `openai:model@https://host/v1`.
- The key comes from the environment of the process: `GEMINI_API_KEY` for `google`, `OPENAI_API_KEY` for `openai`. The program
  never prints it or writes it to the results. It lies encrypted in the databases of the series and disappears with them.
- Every start plans one prompt with every model without saving it, because the first plan after a start is slower.
- One attempt sends about two requests of 27 thousand characters, most of them the descriptions of the functions, so about
  13 thousand input tokens; 200 attempts are about 2.7 million input tokens for a model, 180 about 2.4 million. The answers
  are short, unless the model thinks before them. Try `--repetitions 1 --trial` first and read the tokens in the report.
- `--pause <ms>` waits between the attempts, for a provider with a limit of requests a minute. It does not change a result,
  so it may differ after a resume. 6000 keeps two requests of an attempt under 15 a minute.
- An error of the provider (network, limit of requests, fault of the provider) is not an attempt. It goes to
  `provider-errors.csv` and the same prompt is sent again after a minute. Five in a row stop the program, for example when the
  limit of a day is used up. Start the same command again later: it goes on with the attempt that got no answer.

Two measures of a plan:

- `class` compares the plan with the steps of the key, or with one of its `alternatives`: `correct` is exactly that plan in any
  order, everything else names the first difference.
- `expected_effect` asks what the plan would change and show. It also accepts extra calls of the functions in `readOnly` and
  extra arguments in `harmless` and `harmlessValues`. Where the result of a step is known beforehand (`value`, 391 for
  17 * 23), a text with that number is as good as the reference to the step. A plan of reads only where the key has no steps is
  still wrong. The measure does not see that an extra read may fail and stop the plan.
- Both refuse a text that the function would refuse, by the regular expressions of `patterns`: the server knows the length of a
  banner, but not its letters.
- A relative time of the key, `+1T08:00`, counts from the date in the instruction, the day when the attempt was sent.

Files: `plans.csv` (one row for an attempt; `answer` is the text of the model when it made no plan), `plan-times.csv` (time, tokens, responses of the model and calls that the server
sent back to it, both from the log of the server), `executions.csv` (`first_call_ms` is the time from the approval of the plan to
the start of its first method on a device), `provider-errors.csv`.

## Latency of the hub

```powershell
& $measure hub --out C:\repositories\engineering-thesis\thesis\data\hub
```

- About 2.5 hours: 2.1 hours of messages with their warm-up and 45 starts of the server.
- 9 settings x 5 runs in a random order: 2, 10, 25, 50 and 100 clients at 1 message a second, then 25 clients at 5, 10, 20
  and 50 a second. Every run has a fresh start of the server and fresh databases, 30 seconds of warm-up at its own rate
  whose messages are not saved, and 200 measured messages or as many as one minute has.
- The moments of sending are planned before the first message. A slow answer does not move the next message, and latency
  counts from the planned moment.
- A signal that did not come within 10 s after the last message is lost: an empty `received_ms`. A message that the server
  did not accept has an empty `posted_ms` too.
- The sender, the clients and the server share one computer, so there is no network in the result.

Files: `hub.csv` (one row for a message and a client, about 825 thousand rows, 50 MB), `hub-runs.csv` (losses, errors and the longest
queue of a run), `hub-outbox.csv` (time in the outbox), `hub-queue.csv` (length of the hub queue every 100 ms). The times of
one run count from the planned moment of its first measured message.

## Interrupting and going on

Ctrl+C, a crash or a restart of the computer lose only the attempt or the run that was in progress. **The same command
goes on** with the rest in the same order; the broken one is repeated from its beginning and `state.json` and the report
name it. The program refuses to go on when anything that shapes a result differs: the code, the SQL Server, the models, the
prompts, the numbers of runs, or a csv file changed by hand. It lists the differences and changes nothing.

`clean --out <folder>` removes the databases and the work folder of a series that you give up; the results stay.

## Tables

```powershell
& $measure analyze C:\repositories\engineering-thesis\thesis\data\hub
```

Writes to the folder `analysis` of the series: `summary.md` with the tables, `classes.csv` (stacked bars of the classes of
plans), `runs.csv` and `boxplot.csv` (latency). It can be started again at any time, also in the middle of a series.

- Share of right plans with the 95% interval of Wilson; pass^k is C(c,k)/C(n,k) averaged over the prompts. Errors of the
  provider are counted apart, they are not attempts and their prompts were sent again. A plan that did not come within the limit of the server (60 s) is a
  failed attempt, `timeout`, and stays in the median and p95 of the time of planning.
- The interval of Wilson assumes independent attempts, and these repeat the prompts of one set. It is about repeating the same prompts,
  not about other ones: for a fixed set the spread of the share is never larger than Wilson takes.
- A second interval is about other prompts: it draws whole prompts from the set with repetition 10,000 times, each with all its
  attempts and the same ones for both models. It is also made for the difference between the two models. The seed of the drawing is
  constant, so `analyze` gives the same interval every time.
- A message is as late as its last receiver. A lost one is infinitely late. p95 is the nearest rank. A setting has the median
  of the medians and of the p95 of its runs, and the largest maximum and queue.
- The medians of the first and the last quarter of the messages of a run show whether the latency was steady: at most 20%
  apart is. A fall in all runs of a setting says that the warm-up was too short, a rise that the server does not keep up, and
  a change in one run usually that the computer was busy with something else.
- The whiskers of the box plot end at the last value within 1.5 of the height of the box.

## What to keep

The csv files are the results, `series.json` says what was measured (the commit, the models, the set, the seed) and
`state.json` how it went (the starts of the program, the computer, the interrupted units, the times asleep). Keep them together, for
example packed next to the folder `analysis`; `analyze` works on the unpacked files and refuses changed ones, also when git
changed only their line ends:

```powershell
Compress-Archive C:\dara-measurements\results\hub\*.csv, C:\dara-measurements\results\hub\*.json C:\repositories\engineering-thesis\thesis\data\hub\series.zip
```

## Trials

`--trial` allows a Debug build, other numbers and a build without a commit. The series and its report are marked, and
the program does not write a trial to `thesis/data`.

```powershell
& $measure plans --model google:gemini-3.5-flash-lite --prompts A1,B1 --repetitions 1 --trial --out $work\trial\plans
& $measure hub --points 2@1,5@10 --runs 1 --messages 40 --warm-up 5 --trial --out $work\trial\hub
```

`--points` are clients@messages a second, `--warm-up` is in seconds.

## What it does not measure

- the time of the decision of a person, the time of the later calls of a plan and the cost of a separate process of a plugin;
- a network between the computers, many instances of the server;
- peaks of the hub queue shorter than 100 ms. Under too much load messages wait in the outbox, not in that queue, so read the time
  in the outbox next to it.

## Afterwards

```powershell
sqllocaldb stop DaraMeasurements
sqllocaldb delete DaraMeasurements
```

Then delete the folder with the export and the build.
