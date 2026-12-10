import type { MatchAnalysis } from "./types";

export async function analyzeDemos(
  files: File[],
  signal?: AbortSignal,
): Promise<MatchAnalysis> {
  const form = new FormData();
  for (const file of files) {
    form.append("files", file, file.name);
  }

  const response = await fetch("/api/analyze", {
    method: "POST",
    body: form,
    signal,
  });

  if (!response.ok) {
    let message = `Analysis failed (HTTP ${response.status}).`;

    try {
      const problem = (await response.json()) as {
        title?: string;
        detail?: string;
      };
      message = problem.detail ?? problem.title ?? message;
    } catch {
      const text = await response.text().catch(() => "");
      if (text) message = text;
    }

    throw new Error(message);
  }

  return (await response.json()) as MatchAnalysis;
}
