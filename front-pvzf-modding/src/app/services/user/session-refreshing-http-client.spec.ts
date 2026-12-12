import { HttpClient, HttpError, HttpRequest, HttpResponse } from '@microsoft/signalr';

import { SessionRefreshingHttpClient } from './session-refreshing-http-client';

class ScriptedHttpClient extends HttpClient {
  public readonly sent: HttpRequest[] = [];

  constructor(private readonly outcomes: (HttpResponse | Error)[]) {
    super();
  }

  public override send(request: HttpRequest): Promise<HttpResponse> {
    this.sent.push(request);
    const next = this.outcomes.shift();
    return next instanceof Error ? Promise.reject(next) : Promise.resolve(next ?? new HttpResponse(200));
  }
}

const negotiate: HttpRequest = { method: 'POST', url: '/api/hubs/notification/negotiate?negotiateVersion=1' };

describe('SessionRefreshingHttpClient', () => {
  it('401 : rouvre la session puis rejoue la requête une seule fois', async () => {
    const inner = new ScriptedHttpClient([new HttpError('Unauthorized', 401), new HttpResponse(200, 'OK', '{}')]);
    const refresh = jasmine.createSpy('refresh').and.resolveTo(true);
    const client = new SessionRefreshingHttpClient(inner, () => refresh);

    const response = await client.send(negotiate);

    expect(response.statusCode).toBe(200);
    expect(refresh).toHaveBeenCalledTimes(1);
    expect(inner.sent.length).toBe(2);
  });

  it('401 sans session rétablie : remonte l erreur sans rejouer', async () => {
    const inner = new ScriptedHttpClient([new HttpError('Unauthorized', 401)]);
    const client = new SessionRefreshingHttpClient(inner, () => () => Promise.resolve(false));

    await expectAsync(client.send(negotiate)).toBeRejectedWithError(HttpError);
    expect(inner.sent.length).toBe(1);
  });

  it('403 ou erreur réseau : aucune réouverture de session', async () => {
    const refresh = jasmine.createSpy('refresh').and.resolveTo(true);
    const forbidden = new SessionRefreshingHttpClient(new ScriptedHttpClient([new HttpError('Forbidden', 403)]), () => refresh);
    const offline = new SessionRefreshingHttpClient(new ScriptedHttpClient([new Error('network')]), () => refresh);

    await expectAsync(forbidden.send(negotiate)).toBeRejected();
    await expectAsync(offline.send(negotiate)).toBeRejected();
    expect(refresh).not.toHaveBeenCalled();
  });

  it('sans réouverture branchée (avant authentification) : l erreur remonte', async () => {
    const client = new SessionRefreshingHttpClient(new ScriptedHttpClient([new HttpError('Unauthorized', 401)]), () => null);

    await expectAsync(client.send(negotiate)).toBeRejectedWithError(HttpError);
  });
});
