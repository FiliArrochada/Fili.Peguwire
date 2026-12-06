# Cross-project takeaways for Peguwire's companion

Read by Claude's memory and proactive researcher (A2), Stage 2.

- **Retrieval without a local embedding model.**
  - N.E.K.O shows BM25 with an n-gram tokenizer is enough as the main recall path.
  - desktop-kanojo and YuriOS degrade to recency, or to nothing, without embeddings.
  - mem0 cannot search without them.
  - In C#, a BM25 over a few thousand entries is trivial and needs no dependency.
- **Provenance must be enforced, not just labelled.** N.E.K.O's source grading combined with YuriOS's path:span source on every memory covers both "who said it" and "where is it".
- **The agent-reporting rule (numbers and ids only)** fits N.E.K.O's logging discipline: memory text never reaches logs, only counts and ids. A Peguwire memory store should keep that split.
- **Anti-nag stack** to combine:
  - YuriOS's interrupt score with quiet hours, a daily cap and a SUGGEST outcome.
  - N.E.K.O's back-off, directives drop gate, mention cooldown, anti-repeat and reason codes.
  - One shared cooldown across all initiating paths, which is desktop-kanojo's bug to avoid.
