# Validation scope — V009

V009 is a source-only documentation/evidence update. Application and test source are unchanged from V008. All actual tests used synthetic data; no installed game catalog, real API key, cloud request, game asset, release binary or private data is bundled.

| Check | Verified result |
| --- | --- |
| V008 .NET Release / xUnit | 65/65 tests passed, no build errors |
| Existing executable offline PO smoke | exit 0 |
| Hidden WinForms provider/port/model controls | 5/5, no visible form, handle or Load |
| Real Ollama Gemma CPU localization | V004 regression and fresh 24/24 structural/placeholder checks; one fresh style issue. V006 language directions five of six semantic examples (Turkish-English nuance error) |
| Real llama.cpp Gemma CPU | two keyed translations 2/2, real model list, isolated loopback, CPU-only |
| Real four additional formats | corrected 5/5 cases / 6 strings after strict JSON Schema and exact stable IDs; independent Python JSON/CSV parser corrected a raw Unicode-escape oracle false negative |
| Independent GNU gettext | actual V008 production PO components generated 5/5 synthetic translations, source unchanged, `msgfmt --check --check-format` exit0, `msgunfmt` exit0, GNU gettext 0.22.4 |
| Actual Python gettext runtime | contextual button/state, interpolation, zero/one/two plural, source/target header verified |
| Independent parsers and runtime | 12/12 (8 gettext/runtime checks and Java JSON, SMAPI JSON, Bedrock lang, Unity CSV) |

The real generated PO and compiled MO were validated locally but are not distributed in this source export. Reproduce tests with your own synthetic input, GNU gettext, and an installed approved local model. The exact tested PO output SHA-256 was B66AABA45C2ABDD1F89C87BEE5DD2A33E56E1F3DD07B451DCA67FC39C5B93D07; compiled MO SHA-256 12606D45F077A443D26DCB3B444DC804F57EB5C9A90ACFAADF1C60A00D7B7FA9.

## Remaining acceptance limits
- Visible WinForms end-to-end manual operation was not verified. An alternate desktop isolation preflight was blocked, so no window was displayed on the user's desktop; actual PO generation used the same production reader, translator, placeholder validator and writer in an isolated synthetic harness.
- LM Studio integration was mock-tested only; no LM Studio runtime was installed or started. Real Gemini/OpenAI/Claude cloud services remain unavailable in the V009 UI and unverified; no real key or API call used.
- No runtime Godot, Minecraft, Stardew or Unity engine/import validation. Format-level compatibility only, limited to documented subsets.
- Language accuracy is not guaranteed; independent human review of production content is essential. No automatic model downloads or public service exposure. Target Russian PO is blocked; other local format language options are not exhaustively tested.
- Prior exact NuGet advisory audit of unchanged locked dependency set returned no known entries at the audit time; this is not a guarantee of security or runtime/OS patch status. Project MIT license does not cover third-party game files or models.
## V010 additional verification
The V009 incomplete existing PO header was found by an actual isolated GUI mock translation to lack charset metadata and fail GNU msgfmt. V010 writes factual UTF-8 Content-Type, MIME-Version and encoding metadata while preserving authored optional fields, and rejects invalid UTF-8/NUL input. No invented project/translator metadata. 68/68 tests passed, no build warnings. Native alternate desktop preflight proved input desktop unchanged. Actual Start clicks and completion succeeded for LM Studio-compatible PO mock (3 records, success dialog acknowledged) and llama.cpp-compatible JSON mock (2 records), source files unchanged, four loopback HTTP calls, no real AI provider. Generated PO msgfmt --check --check-format exit0 and msgunfmt exit0; optional missing author/project metadata warnings are expected for intentionally incomplete synthetic fixture. Independent runtime/JSON 7/7 including UTF-8 charset, source/target and context. The preceding V009 failure is retained in private test evidence. This verifies actual WinForms workflow against a mock backend, not actual visual review of user's desktop, live LM Studio, or game engine imports. The real local model tests recorded above remain separate. No model downloads or cloud calls.

## V011 scope
Actual official Godot 4.8-stable headless editor import and TranslationServer runtime checks passed 20/20 against earlier unchanged V010 GUI mock PO and V008 real Gemma PO plus a synthetic distinct plural control; three log groups had zero errors/warnings. No actual Minecraft, SMAPI or Unity engine installed at checked locations. V010 further format audit found two narrow gaps (line break loss and complex Unity Smart String corruption), addressed by V011 with conservative explicit unsupported-format rejection, without changing the canonical translation prompt. App-specific model/provider and actual engine tests remain separately scoped.

V011 complete offline regression 76/76 (previous 68 plus 8), independent production-assembly format audit 16/16, independent standard-library file parse and absent-invalid-output checks 5/5. V010 audit 14/16 retained; V011 linebreak oracle removes the protected token and the additional unit cases prove exact decoded/literal break retention. Tests use synthetic data/mocks, not actual translation models or engines.

## V012 final documented validation (code/test bytes identical to V011)
Fresh V011 actual WinForms Start/OK workflow on an isolated alternate desktop (no user desktop switch), with local mock LM Studio-compatible PO (3/3) and llama.cpp-compatible Java JSON (2/2); source files remained unchanged, four localhost requests with no real model or credential. Build had zero warnings/errors. GNU msgfmt --check --check-format and msgunfmt both exited zero, with expected optional-header warnings; independent GNU runtime/JSON 7/7. Fresh V011 output PO SHA256 3A6E8D401F0AD0AEA1F9C8A623862A6BE963FE8E7F71DA7BDC9AA75B31380684. Official Godot 4.8-stable headless editor import and runtime on this freshly produced file returned 6/6, zero error/warning log lines, no process remained. Earlier 20/20 Godot verification including real V008 Gemma PO and independent plural control is distinct; no V011 real model inference was run here. Other game engines and LM Studio runtime remain untested. Source-only export is not yet published.
