# Review PR #71

- [x] Read the PR, commits, changed files, and linked issue.
- [x] Check the decision against project settings, relevant behavior, and CI results.
- [x] Post the review on GitHub and verify the posted comment.

## Review

Both commits have clear messages. All four changed files are documentation, and all six GitHub checks passed. A .NET 10 probe against the unsigned DLL and a test-signed build confirmed that `NetCid.Cid` has different assembly-qualified names at the same assembly version. Requested that the author qualify the compatibility statement in the architecture document and PR description. [Posted review](https://github.com/OpaqAI/net-cid/pull/71#pullrequestreview-6291893695).
