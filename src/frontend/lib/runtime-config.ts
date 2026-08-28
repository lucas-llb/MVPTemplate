export type RuntimeAppConfig = {
  name: string;
  description: string;
  locale: string;
};

export const getRuntimeAppConfig = (): RuntimeAppConfig => ({
  name: process.env.APP_NAME?.trim() || "MvpTemplate",
  description: process.env.APP_DESCRIPTION?.trim() || "MvpTemplate frontend",
  locale: process.env.APP_LOCALE?.trim() || "en",
});
