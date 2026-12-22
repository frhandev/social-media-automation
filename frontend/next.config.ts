import type { NextConfig } from "next";

const backendOrigin = process.env.BACKEND_ORIGIN ?? "http://127.0.0.1:5233";

const nextConfig: NextConfig = {
  experimental: {
    serverComponentsHmrCache: false,

    proxyClientMaxBodySize: 101 * 1024 * 1024,
  },

  async rewrites() {
    return [
      {
        source: "/api/v1/:path*",
        destination: `${backendOrigin}/api/v1/:path*`,
      },
    ];
  },
};

export default nextConfig;
