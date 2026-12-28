import type { NextConfig } from "next";

const config: NextConfig = {
  poweredByHeader: false,
  // Not needed yet, and past security advisories affected the image service.
  images: { unoptimized: true },
};

export default config;
