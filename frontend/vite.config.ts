import { defineConfig, type Plugin } from "vite"
import react from "@vitejs/plugin-react"
import { spawnSync } from "node:child_process"
import { mkdirSync, readFileSync } from "node:fs"
import { homedir } from "node:os"
import path from "node:path"
import { fileURLToPath } from "node:url"

/**
 * Exports the ASP.NET Core development certificate, the same one the backend uses.
 * The page needs HTTPS: from an HTTP page Chrome does not send the session cookie to the HTTPS API.
 */
function readDevCertificate() {
  const folder = process.env.APPDATA
    ? path.join(process.env.APPDATA, "ASP.NET", "https")
    : path.join(homedir(), ".aspnet", "https")
  const cert = path.join(folder, "flashcard-trainer.pem")
  mkdirSync(folder, { recursive: true })

  const args = ["dev-certs", "https", "--export-path", cert, "--format", "Pem", "--no-password"]
  if (spawnSync("dotnet", args).status !== 0) {
    throw new Error("No development certificate. Run once: dotnet dev-certs https --trust")
  }

  return {
    cert: readFileSync(cert),
    key: readFileSync(path.join(folder, "flashcard-trainer.key")),
  }
}

/** React Fast Refresh adds an inline script to the page, but only on the dev server. */
const allowInlineScriptsInDev: Plugin = {
  name: "allow-inline-scripts-in-dev",
  apply: "serve",
  transformIndexHtml: (html) => html.replace("script-src 'self'", "script-src 'self' 'unsafe-inline'"),
}

/** The production build is only static files and does not need Node.js. */
export default defineConfig(({ command }) => ({
  plugins: [react(), allowInlineScriptsInDev],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  server: {
    host: true,
    port: 3000,
    // The build does not need a certificate. The preview server uses this value too.
    https: command === "serve" ? readDevCertificate() : undefined,
    allowedHosts: true,
  },
  preview: {
    host: true,
    port: 3000,
  },
}))
