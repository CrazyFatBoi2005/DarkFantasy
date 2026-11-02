# Terminal text reveal implementation plan

**Goal:** Display five wrong glyphs then the correct glyph for every menu character on opening.
**Architecture:** Native Text subclass animates mesh generation only; logical labels and input values remain real.

- [x] Add pure frame/visible-glyph rules with deterministic private randomness and whitespace preservation.
- [x] Add frame-capped unscaled-time reveal, replay lifecycle and focused-input completion.
- [x] Integrate all menu labels and page/reopen/language hooks.
- [x] Verify eight focused tests, full test baseline, bilingual render review and local lobby smoke.
- [x] Capture a real Unity frame sequence and encode a short effect preview.
