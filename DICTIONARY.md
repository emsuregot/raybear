# Raybear for Windows · JEFFNET dictionary 1.1.0

Extract to a new folder. Quit your current Raybear from the tray, then double-click **Build and run.cmd** on Windows with .NET Framework 4.8. This compiles the launcher, runs local parser and command checks and starts Raybear. On subsequent launches run raybear.exe. Your existing 1.0.0 settings are shared. You can return to the previous version by quitting this copy and starting the original.

Press Alt+Space and type `:dict ephemeral`. After a 420 ms pause, Raybear sends the term (including partial words if you pause mid-word) to https://dictionaryapi.dev for English definitions. This command is available independently of Web searches. Up to 100 successful lookups are cached in memory. The paper panel uses Noto Serif and Inter where installed, with Georgia and Segoe UI as fallbacks.

- Up and Down or the mouse wheel move through senses.
- Ctrl+C copies the full definition and closes Raybear. Selected input text takes priority. Long definitions may be clipped on screen.
- Esc clears the command. Enter retries a failed request.
- Ctrl+Enter opens your configured :dict link if Web searches is enabled.

Definitions via Free Dictionary API. See https://en.wiktionary.org/wiki/ followed by the word for contributing editors. Licence details appear when supplied by the API. https://creativecommons.org/licenses/by-sa/3.0/ and https://creativecommons.org/licenses/by-sa/4.0/
