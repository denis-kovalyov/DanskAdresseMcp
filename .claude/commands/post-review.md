---
description: Post the findings of the last /pr-review (or /code-review) to a GitHub pull request, each labeled as an AI review
argument-hint: <PR number> [which findings to skip, e.g. "except 4 and 7"]
allowed-tools: Bash(gh pr view:*), Bash(gh pr diff:*), Bash(gh api repos/{owner}/{repo}/pulls/*/reviews --method POST --input *), Bash(git show:*), Bash(git fetch origin pull/*), Read, Write
---

Post the findings from the most recent `/pr-review` (or built-in `/code-review`) in this conversation to pull request #$ARGUMENTS as ONE GitHub review.
If there is no review in this conversation yet, stop and say: "Run /pr-review <PR number> first."

Rules:

1. Every comment body, and the review's overall body, MUST start with exactly this line, followed by an empty line:
   🤖 Claude Code review
2. Post only the findings the user did not exclude in the arguments. Keep each finding's wording, severity and
   suggested fix; add nothing new.
3. Inline comments may only point to lines that are part of the PR diff at the chosen commit (see "How to post"),
   on the new side (`"side": "RIGHT"`). A finding whose line is not in the diff goes into the review body instead,
   with its file and line.
4. The review body starts with the label line, then one sentence: "Automated review generated with Claude Code
   (/pr-review) and posted by the PR author; replies explain what was changed and why.", then a short list of
   any findings that could not be placed inline.

How to post:

- Pick the commit the comments belong to, ONCE, and use it for everything below (`<commit>`):
  - If this conversation shows which commit the review covered (a head SHA in its output or in a `gh pr view`
    result it ran), use that commit, even if the PR has moved on since. GitHub then places each comment on that
    version's line and marks it "outdated" where the code changed later.
  - Otherwise use the current head: `gh pr view <PR number> --json headRefOid --jq .headRefOid`, and tell the user
    that the lines are checked against the current head because the reviewed commit is unknown.
- Check every inline comment before posting: read the file at `<commit>` with `git show <commit>:<path>`
  (if git doesn't know the commit, run `git fetch origin pull/<PR number>/head` first) and confirm that the line
  still holds the code the finding is about. If that code moved, use its new line number.
  If it is gone, or you can't tell, put the finding into the review body instead (rule 3).
- Write the review as JSON to a temporary file OUTSIDE the repository (never commit it):
  `{"commit_id": "<commit>", "event": "COMMENT", "body": "...", "comments": [{"path": "...", "line": 0, "side": "RIGHT", "body": "..."}]}`
- Post it with exactly this command, keeping `{owner}` and `{repo}` literally (gh fills them in from the current
  repository; the pre-approved permission matches only this form):
  `gh api repos/{owner}/{repo}/pulls/<PR number>/reviews --method POST --input <file>`
- If GitHub answers 422 because a line is not in the diff, move that finding into the review body and retry once.
- Delete the temporary file, then reply with the link to the review, the number of comments posted, and which
  findings had to move to another line or into the review body.

Never use `--comment` of /code-review for this, never approve or request changes (always `"event": "COMMENT"`),
and never post anything if the user excluded all findings. Use no other `gh api` call: anything else is not
pre-approved and needs the user's confirmation.
