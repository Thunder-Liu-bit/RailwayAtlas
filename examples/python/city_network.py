"""Optional NetworkX example. Each edge is a direct service, not a physical track."""

import argparse
from pathlib import Path

import networkx as nx

from report import open_pack, query


def build_graph(path):
    graph = nx.DiGraph()
    with open_pack(path) as db:
        # Include cities with no stations and cities without direct intercity calls.
        graph.add_nodes_from(tuple(r) for r in db.execute("SELECT province, city FROM admin_city"))
        for p1, c1, p2, c2, trips in query(db, "city_edges"):
            graph.add_edge((p1, c1), (p2, c2), trips=trips)
    return graph


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="按不同直达目的地数量排列城市")
    parser.add_argument("pack", type=Path)
    graph = build_graph(parser.parse_args().pack)
    print("城市", len(graph), "· 直达方向", graph.number_of_edges(), "· 孤立节点", nx.number_of_isolates(graph))
    print("按可直达城市数排名前十")
    for (province, city), count in sorted(graph.out_degree(), key=lambda item: (-item[1], item[0]))[:10]:
        print(province, city, count)
