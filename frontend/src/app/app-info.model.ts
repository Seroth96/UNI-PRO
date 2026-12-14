export type AppEnvironment = 'Staging' | 'Local' | 'Production';

export interface AppInfo {
  readonly environment: AppEnvironment;
  readonly version: string;
  readonly commitSha: string;
}
