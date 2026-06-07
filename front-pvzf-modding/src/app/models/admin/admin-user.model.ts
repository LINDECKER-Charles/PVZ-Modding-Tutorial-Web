export interface AdminCountByLabel {
  label: string;
  count: number;
}

export interface AdminPlayerSummary {
  deckCount: number;
  ownedCards: number;
  rarityBreakdown: AdminCountByLabel[];
  statusBreakdown: AdminCountByLabel[];
}

export interface AdminCollectionCard {
  card: {
    quantity: number;
    card: {
      id: number;
      name: string;
      cost: number;
    };
  };
  type: string;
  status: string;
  rarity: string;
}

export interface AdminDeckOverview {
  id: number;
  name: string;
  visibility: boolean;
  createdAt: string;
  cardCount: number;
}

export interface AdminPredefinedDeck {
  key: string;
  name: string;
}

export interface AdminUpdateResources {
  cardDust: number;
  cardFragment: number;
}
