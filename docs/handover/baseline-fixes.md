# Fixes: baseline

Branch `fix/baseline-review`, for the findings in `baseline-review.md`.

- **Tests:** 158 passed, 0 failed (123 before), in Debug and Release. Release build without warnings, `dotnet format
  --verify-no-changes` and Slopwatch clean. Run on Windows only.
- **"Failed before the fix"** means the test was run against the code without that fix and failed.

| Finding | Fix | Test | Failed before the fix |
|---|---|---|---|
| F1 (`4d677a8`) | Bodies are read as bytes and decoded as UTF-8; a byte order mark is stripped | `GetAddressAsync_turns_every_response_into_a_result`: `windows-1252` and `utf8` for 200, 404, 502. `A_body_is_read_as_UTF_8_with_or_without_a_byte_order_mark` | Yes, all 6 charset cases. The byte order mark test guards the new decoding: it failed with the stripping left out |
| F2 (`e89b67d`) | The key is normalized once, when the options are created; `ApiKeyStartupWarnings` logs one warning per correction | `The_API_key_is_normalized_once_with_a_warning_for_each_correction`, 16 rows through the real registrations, including every row of the review's table | Yes, 14 rows. The other 2 are controls (a clean key, `Bearerish-…`) |
| F3 (`ac1cfd1`) | `AllowDuplicateProperties = false`. A list is split leniently and each item read strictly, so one duplicate doesn't fail the list | Duplicate in an object, a list item and an error body; lone `\uD800` in a property name (body, error body, list item) | Yes for the three duplicate tests. The list item test also failed with the flag alone. The `\uD800` tests passed before: nothing threw, so the `catch` is unchanged |
| F4 (`e48cee5`) | Tests only | Reverse-geocoding message tests run under `da-DK` | Yes: 4 failed with `Invariant()` changed to the current culture |
| F5 (`498f770`) | `mcp-name:` line in the README; `docs/architecture.md` says "prepared for the registry, not published yet" | `Readme_names_the_server_as_server_json_does`, `The_server_json_description_fits_the_registry_limit` | Yes. The length test passes on the current text; it failed with a description over 100 characters |
| F6 (`8342426`) | `distanceMeters` in the reverse-geocoding result (absent elsewhere); the description states the 3 km border case | Service and tool tests with an independently computed distance (95.8 m); the description's number is checked against the constant | Yes |
| F7 (`b4e745a`) | A call-tool filter (`ArgumentErrors`) compares the arguments with the input schema and names the bad ones. The SDK's own exception names none | `ArgumentErrorsTests`: 5 cases through a real MCP client and server | Yes, all 5 with the filter disabled |
| F7, rest | Known limits in `docs/architecture.md`: a lone `\uD800` in an argument gives JSON-RPC -32603; of a duplicated argument the last value wins | – | – |
| F8 (`fbb4b18`) | Host defaults are off; configuration is environment variables and command line, plus the `Logging` section of those | `A_broken_appsettings_json_in_the_working_folder_is_ignored_and_environment_variables_are_read` starts the built server | Yes: the server exited with `InvalidDataException` |
| F9 (`3d19a4a`) | The package smoke test sends `tools/list` and checks the four names | The workflow step itself | The step's script was run locally against the built server: it passed, and failed with `.WithTools<AddressTools>()` removed. Not run in CI yet |
| F10 | The branch includes the commit of `chore/milestone-workflow`, which was not on `main` yet | – | – |
| Lesson 5 (`05d63b5`) | Two empty distance inputs: the error names both parameters | `GetDistanceByAddresses_names_the_empty_parameter` | Yes |
| Checklist (`bb446f6`) | The review's ten lines | – | – |
