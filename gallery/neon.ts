import { defineConfig } from "@neon/config/v1";

export default defineConfig({
  functions: {
    gallery: { name: "Attendance Island gallery", source: "src/index.ts" },
  },
});
