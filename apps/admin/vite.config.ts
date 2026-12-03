import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// In development the API runs separately (dotnet run, http profile); requests to /api are proxied to it,
// so the browser sees one origin and no CORS setup is needed.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': process.env.NAJM_API_URL ?? 'http://localhost:5191',
    },
  },
})
