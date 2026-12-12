import { HttpClient, HttpError, HttpRequest, HttpResponse } from '@microsoft/signalr';

/** Rouvre la session (rotation du refresh token) ; `true` si une session valide est rétablie. */
export type SessionRefresher = () => Promise<boolean>;

/**
 * Client HTTP du hub SignalR. Le serveur ferme la connexion à l'expiration du jeton d'accès
 * (`CloseOnAuthenticationExpiration`) ; la reconnexion automatique renégocie alors avec un
 * cookie expiré et reçoit un 401. Ce client rouvre la session puis rejoue la requête une seule
 * fois : la négociation suivante, puis l'upgrade WebSocket, partent avec le nouveau cookie.
 * Sans session rétablie, l'erreur d'origine remonte et la reconnexion s'arrête.
 */
export class SessionRefreshingHttpClient extends HttpClient {
  constructor(
    private readonly inner: HttpClient,
    private readonly refreshSession: () => SessionRefresher | null,
  ) {
    super();
  }

  public override async send(request: HttpRequest): Promise<HttpResponse> {
    try {
      return await this.inner.send(request);
    } catch (error) {
      const refresh = this.refreshSession();
      if (!(error instanceof HttpError) || error.statusCode !== 401 || !refresh || !(await refresh())) {
        throw error;
      }
      return this.inner.send(request);
    }
  }

  public override getCookieString(url: string): string {
    return this.inner.getCookieString(url);
  }
}
