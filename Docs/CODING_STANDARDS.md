# Coding standards

- Use PascalCase for top-level folders such as AudioTools, Docs and Tests. Keep platform names such as .github intact.
- Follow .editorconfig for C#. Use UTF-8, LF, four spaces and a final newline. Avoid unrelated formatting changes.
- Use PascalCase for types and methods and camelCase for parameters and locals. Specify units in names or API documentation.
- Follow the [dependency boundaries](ARCHITECTURE.md). Keep simulation, bots, profiles and transport independent of Unity. Preserve serialized field names and .meta files.
- Run reference replays without instrumentation. Measure allocations before and after modifying hot paths. Never reuse memory still owned by an outgoing message.
- Check field order, ranges and both ends of a protocol change. Test failed writes, retry, preservation of original saves and warnings in both languages.
- Write shared material and diagnostics in English. Keep Czech text in localized game strings. Test new settings, explicit resets and upgrades separately.
- Silence each automated process at launch and isolate its test data. Preserve system volume and player preferences.
- Explain dependencies and document licenses. Exclude secrets, caches, build outputs and IDE files.
