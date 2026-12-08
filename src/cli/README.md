# arm — CLI

Command-line client for Olve.AgentRuntimeManager. It is hand-written on the Hey API TypeScript
client that `npm run generate` (repo root) produces in `artifacts/clients/ts`, and it is compiled to a
single self-contained binary with `bun build --compile`.

## Usage

```
arm <group> <command> [arguments] [options]

arm session create <prompt> [--provider X] [--model X] [--caller X] [--timeout-seconds N]
                   [--idempotency-key KEY] [--env NAME=VALUE]... [--use-env NAME]...
                   [--repo URL[#REF]]... [--tool NAME]... [--no-tools] [--skill NAME]... [--no-skills]
arm session list [--status X,Y] [--caller X] [--after DATE] [--before DATE] [--limit N] [--offset N]
arm session get <id>
arm session conversation <id>
arm session activity <id> [--limit N]
arm session message <id> <text> [--caller X]
arm session kill <id> [--caller X] [--reason TEXT]
arm session delete <id>

arm env [list] | arm env set <name> <value> [--default] | arm env delete <name>

arm events [--event X,Y] [--exclude-event X,Y] [--last-event-id ID]

arm provider list | arm provider [health]
arm tool [list]
arm skill [list] | arm skill get <name> | arm skill install <name> <url>[#ref] [--path FOLDER] [--default] | arm skill remove <name>
arm mcp [list] | arm mcp get <name> | arm mcp set <name> <description> [--env NAME=VALUE]... [--] <command> [<args>...] | arm mcp delete <name>

arm server [info]

arm login [--device | --browser] | arm logout
arm config [list] | arm config get <key> | arm config set <key> <value> | arm config unset <key>

arm --help | arm <group> --help | arm <group> <command> --help
arm --version
```

Global options (any position):

| Option | Env | Default | |
|---|---|---|---|
| `--url URL` | `ARM_URL` | `http://localhost:5000` | API base URL (the backend's local dev port) |
| `--token TOKEN` | `ARM_TOKEN` | none | Sent as `Authorization: Bearer …` on every authenticated operation (all but auth-config) |
| `--json` | | | Print the raw API JSON |
| `--pretty` | | on | Human-readable: a table for lists, key/value for objects |

Precedence is flag, then env, then `~/.arm/config.json` (see [Defaults](#defaults)), then the
built-in default. A prompt starting with a dash goes after `--`:
`arm session create --caller me -- "-5 degrees"`. `--after`/`--before` take a date or date-time
(`2026-09-01`, `2026-09-01T12:00:00Z`); a bare date is midnight UTC. An empty option value, a
missing or blank `<prompt>` (or message `<text>`), a `caller` found nowhere (flag, env, config, OS user) and malformed
values (an unknown `--status`, `--limit` outside 1–100, …) are usage errors before any request is
sent.

## Logging in

`arm login` works like `pl login`: it asks the server which OIDC client to use
(`GET /api/auth-config`), logs you in with it, and saves the tokens for that server in
`~/.arm/credentials.json` (0600). It also saves that server as your default `url`, so
`arm login --url https://arm-beta.ovea.pro` switches you to beta. Later commands send the saved
token (unless `--token`/`ARM_TOKEN` is given) and refresh it when it has expired;
`arm logout` forgets it.

- **Browser** (default): authorization code with PKCE, redirected to a listener on
  `http://127.0.0.1:<port>/callback` on the first free port of 48690-48694. The URL is printed too,
  in case no browser opens.
- **Device code** (`--device`; the default over SSH or without a display): open the printed URL
  on any device, approve, and the CLI picks up the token.

The server's OIDC client must allow both: the loopback redirects
`http://127.0.0.1:48690/callback` to `http://127.0.0.1:48694/callback` (central Dex's `olve-cli`
client lists exactly these; Authentik's `olve-arm-spa` allows them with a regex) and the device
code grant.

## Defaults

The API requires `provider`, `model` and `caller` on every create (and `caller` on every kill and message);
the CLI fills them in so you don't have to type them. Each comes from, in order: the flag, the
environment, your settings in `~/.arm/config.json`, then a built-in default:

| Setting | Env | Built-in default |
|---|---|---|
| `url` | `ARM_URL` | `http://localhost:5000` |
| `provider` | `ARM_PROVIDER` | `claude` |
| `model` | `ARM_MODEL` | `sonnet` |
| `caller` | `ARM_CALLER` | your OS user name (`$USER`) |

`arm config set url https://arm-beta.ovea.pro` saves one; `arm config` lists them and where the
file is. `ARM_HOME` moves the folder (default `~/.arm`). The models a server accepts are its own
configuration: `arm provider list` shows them, and any other is refused (`UNKNOWN_MODEL`).

`arm session create` prints `Started session <id>.` when the session got a slot (201) and
`Queued session <id> at position N.` when it is waiting for one (202); with `--json` it prints the
session either way (`status` and `queuePosition` tell them apart). `arm session list` pages newest
first; its footer says which matches are shown and the `--offset` of the next page.

## Activity

`arm session activity <id>` shows what a session's agent did most recently, oldest first, one line
each: `› ` what it said (its first line), `⚙ ` a tool it called (`⚙ Bash → npx mise run ci`) and
`! ` what failed (a tool call, a turn, or, last, why the session failed). `--limit N` asks for the
latest N lines (1–50, default 3); `--json` prints `{ "lines": [{ "kind", "text" }] }`. Lines are
short (at most 200 characters) and leave out thinking and results; `arm session conversation <id>`
has everything.

## Messages

`arm session message <id> "text"` tells a session's agent something and prints what became of it:
`Delivered to session <id>.` while it works (the agent sees it after its current step),
`Held until session <id> starts.` while it's queued (its agent gets it after the prompt), or
`Continued session <id>: queued.` once it has ended: the session runs again, same id and
conversation, its agent resuming where it left off with the message. With `--json` it prints
`{ "delivery": "delivered" | "pending" | "continued" }`. A session that never started (cancelled
while queued) can't continue: 409, exit 4. `arm session conversation <id>` shows the messages as
prompts.

## Repositories

`arm session create --repo URL[#REF]` (repeatable) names a git repository ARM checks out for the
agent before it starts: in its workplace, in a folder named after the repository (the URL's last
segment without `.git`), on a new branch `arm/<first 8 characters of the session id>`. `#REF` starts
it from a branch, tag or commit instead of the repository's default branch; the value is split at
its last `#`, since SSH URLs hold `@` and `:` (`--repo git@github.com:o/r.git#release/1.0`). The
agent starts in the workplace, as without repositories, each in its own folder there. A checkout that fails (no access, an unknown
ref) fails the session with git's error. `arm session get` shows them one per line, each as given
(`URL#REF`) with the folder and branch ARM gave it (`repos  git@github.com:o/r.git#main  folder r
branch arm/1a2b3c4d`; the server names them, also while the session is queued); `--json` has them
as each repo's `folder` and `branch`. An empty URL or ref (`--repo '#main'`, `--repo url#`) is a usage error; two
repositories that would land in one folder are the server's 400.

## Tools

An agent's tools are ARM's own (the provider's built-in tools are never on). `arm tool list` shows
them (`arm_bash`, `arm_file_read`, …), each with whether it's one of the server's defaults (by
default all of them) and what it does. `arm session create --tool NAME` (repeatable) gives the
agent exactly those tools; `--no-tools` gives it none at all (it excludes `--tool`). With neither,
the server's default tools (`default  yes` in `arm tool list`); the CLI has no defaults of its own.
`arm session get` always shows what the agent has (`tools  arm_bash, arm_file_read`, or
`tools  none`); its conversation and
activity show them by ARM's name (`⚙ arm_bash → git status`). A name ARM doesn't have is the
server's 400 `UNKNOWN_TOOL` (exit 1), listing the ones it has. If ARM's tools server can't start, the session fails at once with an error that says so.

## Skills

A skill is a folder with a `SKILL.md` (the open Agent Skills format: YAML frontmatter `name` and
`description`, then the instructions) plus whatever files it brings along, so popular Claude skills
(Anthropic's `anthropics/skills`, plugin marketplaces) install as they are. `arm skill install NAME
URL[#REF] [--path FOLDER] [--default]` installs one from a git repository, or replaces it: `NAME` is
what sessions call it (lower-case letters, digits and dashes), `#REF` a branch, tag or commit (split
at the last `#`, like `--repo`), `--path` the skill's folder in the repository (default: the root).
ARM fetches it and reads the `SKILL.md` for the description; a source it can't fetch is a 400
`SKILL_SOURCE_FAILED` with git's error, a folder without a readable `SKILL.md` a 400 `INVALID_SKILL`
(exit 1). `arm skill list` shows them (name, whether it's `--default`, the source as `url#ref path`,
description), `arm skill get NAME` one in full, `arm skill remove NAME` removes one.

`arm session create --skill NAME` (repeatable) gives the agent exactly those skills to load with
`arm_skill_load` (which must be among its tools); `--no-skills` gives it none (it excludes
`--skill`). With neither, the registered skills flagged `--default`. A session takes copies of its
skills' folders when its agent first starts, so installing, replacing or removing a skill later
doesn't touch sessions that exist. `arm session get` always shows them (`skills  pipelines, pdf`, or
`skills  none`); a name ARM doesn't have is the server's 400 `UNKNOWN_SKILL` (exit 1).

## MCP servers

`arm mcp set NAME DESCRIPTION [--env NAME=VALUE]... -- COMMAND [ARGS...]` registers an external MCP
server, a program ARM starts over stdio, or replaces it whole; the `--` keeps the command's own flags
apart from `arm`'s, so global options go before it:
`arm mcp set memory 'A knowledge graph' -- npx -y @modelcontextprotocol/server-memory@2.0.1`.
`NAME` is what sessions call it (lower-case letters, digits and dashes, at most 32; `arm` and `arm-*`
are reserved). `--env` values aren't secret: anyone with API access reads them back. Registering
doesn't start the server, so a command that can't run shows when a session uses it. `arm mcp list`
shows them (name, command, description), `arm mcp get NAME` one in full, with its env,
`arm mcp delete NAME` unregisters one.

`arm session create --tool NAME` gives the agent all of a server's tools; `arm tool list` shows the
servers beside ARM's own tools, never as defaults, so `--tool` lists what the agent gets:
`--tool arm_bash --tool memory`. The agent calls them `memory__create_entities`, and conversations
and activity show `memory/create_entities`. A session takes the definition when it's created, so
changing or deleting a server later doesn't touch sessions that exist. A server that doesn't start
within 120 s, or has a tool ARM can't give the agent, fails the session with the reason; one that
dies later has its calls return errors.

## Environment variables

`arm env set NAME VALUE [--default]` registers a variable agents get in their environment;
`arm env list` shows them (name, value, whether it's `--default`, when it was last updated) and
`arm env delete NAME` unregisters one. A `--default` variable goes to every agent; otherwise it
only reaches sessions that ask for it by name with `arm session create --use-env NAME`. Where a
session's own `--env NAME=VALUE` names the same variable, the session's value wins.

Sessions take the registered values when they're created, so changing or deleting a variable later
doesn't touch sessions that already exist. Names ARM sets for its agents itself (`PATH`, `HOME`,
`CLAUDE_*`, `ARM_*`, …) are refused. Values aren't secret: anyone with API access reads them back,
so don't register credentials this way.

`arm events` tails `GET /api/events` (Hey API's SSE client) until Ctrl+C, which exits `0`. By
default it prints one line per event (`12:03:04 session.created <sessionId> "prompt"`, local
time; heartbeats hidden; `session.killed` shows `source=`, `caller=` when a user killed it, and
the reason); with `--json` it prints NDJSON, one `{"event","id","data"}` object per
line (heartbeats included, without an `id`), e.g. `arm events --json | jq .data`. Filters are
enforced by the server (`session.*` matches a namespace; an unknown name is a 400, exit 1). A
dropped connection is retried with backoff; a stream the server ends (e.g. a redeploy) is
reopened with `Last-Event-ID`, so nothing retained is missed. `--last-event-id` starts from an id
seen in earlier `--json` output.

### Exit codes

| Code | Meaning |
|---|---|
| `0` | Success (and Ctrl+C on `arm events`) |
| `1` | Any other API error (400, 401, 5xx other than 503, …), a network error, or an unexpected failure |
| `2` | Usage error: unknown command or option, missing argument, malformed option value |
| `3` | Not found (404), e.g. no such session |
| `4` | Conflict (409): killing a session that already ended, deleting one that hasn't, messaging one that never started |
| `5` | Unavailable (503): the session queue is full, or the server is draining |

Errors always go to **stderr**, so stdout only ever holds successful output. The API's error
envelope `{ "error": { code, message, details } }` is printed as `error: 404 Not Found:
SESSION_NOT_FOUND: …`, followed by one line per entry of `details.problems` when there are
several. With `--json`, the error is printed to stderr as JSON: the API's envelope when there is
one, otherwise an envelope of the same shape (`HTTP_<status>`, `NETWORK_ERROR`, `USAGE`).

## Develop

```bash
npm run typecheck   # tsc --noEmit (regenerates the client first)
npm test            # bun test: parsing, formatting, exit codes, commands against a fake fetch
npm start -- session list   # run from source with bun
npm run build       # → artifacts/cli/arm (single binary, ~80 MB, depends only on libc)
npm run build:all   # → artifacts/cli/arm-{linux-x64,linux-arm64,darwin-arm64} (downloads Bun runtimes)
```

`prebuild`/`pretest`/`pretypecheck` run the root `npm run generate`. `@arm/client` is a tsconfig
path alias to `artifacts/clients/ts` (Bun honours it when bundling).

## Adding commands

Each command group is a `CommandGroup` in `src/commands/<group>.ts` (name, summary, and commands
with their positional `args`, `options` and an async `run` that returns `{ json, pretty }`, or
`undefined` after streaming its own lines through `ctx.stdout`, as `events` does until
`ctx.signal` aborts). A group's `defaultCommand` runs when none is named (`arm events`).
Register it in `src/commands/index.ts`; parsing, help, `--json`/`--pretty` output and exit codes
come from the runner in `src/cli.ts`.
