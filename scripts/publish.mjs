import { copyFileSync, readdirSync, rmSync } from "node:fs";
import { join, resolve } from "node:path";
import { spawnSync } from "node:child_process";

const supportedRids = [
  "win-x64",
  "win-arm64",
  "linux-x64",
  "linux-arm64",
  "osx-x64",
  "osx-arm64",
];
const rid = process.argv[2] ?? "win-x64";

if (!supportedRids.includes(rid)) {
  console.error(`Unsupported runtime ID "${rid}". Use one of: ${supportedRids.join(", ")}`);
  process.exitCode = 1;
} else {
  const outputDir = resolve("artifacts", rid);
  rmSync(outputDir, { recursive: true, force: true });
  const publish = spawnSync(
    "dotnet",
    [
      "publish",
      "Tsuki.csproj",
      "-c",
      "Release",
      "-r",
      rid,
      "--self-contained",
      "true",
      "-p:PublishSingleFile=true",
      "-p:IncludeNativeLibrariesForSelfExtract=true",
      "-p:DebugType=None",
      "-p:DebugSymbols=false",
      "-p:CopyDebugSymbolFilesFromPackages=false",
      "-o",
      outputDir,
    ],
    { stdio: "inherit" },
  );

  if (publish.error) {
    console.error(`Failed to start dotnet publish: ${publish.error.message}`);
    process.exitCode = 1;
  } else if (publish.status !== 0) {
    process.exitCode = publish.status ?? 1;
  } else {
    for (const entry of readdirSync(outputDir, { withFileTypes: true })) {
      if (entry.isFile() && /\.(pdb|xml)$/i.test(entry.name)) {
        rmSync(join(outputDir, entry.name));
      }
    }

    copyFileSync(resolve("LICENSE"), join(outputDir, "LICENSE"));
  }
}