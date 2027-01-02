import type { SocialAccountStatus } from "./SocialAccountStatus";

export const YOUTUBE_OAUTH_RETURN_PATH = "/social-accounts" as const;

export type ConnectYouTubeRequest = {
  returnPath: typeof YOUTUBE_OAUTH_RETURN_PATH;
};

export type AuthorizationUrlResponse = {
  authorizationUrl: string;
};

export type SocialAccountResponse = {
  id: string;
  platform: "youtube";
  displayName: string;
  providerAccountId: string;
  status: Exclude<SocialAccountStatus, "not_connected">;
  scopes: string[];
  lastVerifiedAtUtc: string | null;
};
