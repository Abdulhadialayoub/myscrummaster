# One-Week Team Trial

Goal: find out whether MSM warns people early enough to avoid duplicate work, with 2-3 developers on one real repository.

## Host: start the server (once)

You need Docker, and every developer must be able to reach this computer (same network or VPN).

1. Create `.env.trial` with random secrets. This prints nothing and does not replace an existing file:

   ```powershell
   .\scripts\new-trial-env.ps1 -PublicUrl http://192.168.1.20:8080
   ```

   Use the address of the computer that runs the server.
2. Start it, then open the address from step 1:

   ```powershell
   docker compose --env-file .env.trial -f docker-compose.prod.yml up -d --build
   ```

3. **Sign up first.** The first account becomes the administrator.
4. In **Projects & Team**, create a project. Its repository name must match the name `msm status` shows in your repository.
5. Send the server address and the invite code to the other developers. Do not post the code in public.

Back up before you update the server (see section 7 of [the deployment guide](deployment.md)). `docker compose --env-file .env.trial -f docker-compose.prod.yml down` keeps the data; adding `-v` deletes it.

Over plain HTTP, anyone on the same network could read tokens. Use it only on a network you trust, and use HTTPS for anything else.

## Every developer: join (about 10 minutes)

1. Open the server address, sign up, and join with the invite code in **Projects & Team**.
2. Create a token in **Tokens (PAT)** and copy it.
3. Install, using your server address:

   ```powershell
   irm http://192.168.1.20:8080/install.ps1 | iex
   ```

   The programs are not code-signed yet, so Windows may warn you the first time.
4. Run `msm-tray`, check the server address, paste the token, then choose **Repositories > Add Repository**.
5. In the same menu, choose **Connect AI Tool**, then restart that tool and approve `msm` if it asks.
6. Check **Live Team Radar** in the dashboard: you should appear with your branch.

MSM sends file names, function names, branch, line counts and task text. It never sends file contents.

## During the week

- Put the work in a `plan.md` with `## Milestone`, `### Section` and `- [ ] task` lines, and ask your AI agent to run `msm_sync_plan`.
- Before each task, tell your agent: "Start this task with msm_start_task".
- Keep the tray app running while you work.

Write one line whenever an alert appears, or should have appeared:

| Date | Who | File or task | Alert? (yes / missed) | Useful? (yes / false alarm) | What you did |
|---|---|---|---|---|---|

## After the week: decide

Continue if all of these are true:

- At least one real clash was avoided or found earlier than Git would have shown it.
- More than half of the alerts were useful.
- Everyone still had the tray app running on the last day.

If alerts were mostly noise, improve matching first. If people stopped using it, fix setup and daily use first.
