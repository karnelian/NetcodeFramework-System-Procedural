using UnityEngine;
using System;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>BSP 공간 분할 노드</summary>
    public class BSPNode
    {
        public RectInt Rect;
        public BSPNode Left;
        public BSPNode Right;
        public RectInt? Room;

        public bool IsLeaf => Left == null && Right == null;
    }

    /// <summary>BSP 기반 방 생성기</summary>
    public static class BSPGenerator
    {
        /// <summary>BSP 분할 후 방 목록을 반환</summary>
        public static List<RectInt> Generate(int width, int height, int depth,
            int minRoomSize, int maxRoomSize, float roomPadding, System.Random rng)
        {
            var root = new BSPNode { Rect = new RectInt(0, 0, width, height) };
            Split(root, depth, minRoomSize, rng);
            CreateRooms(root, minRoomSize, maxRoomSize, roomPadding, rng);

            var rooms = new List<RectInt>();
            CollectRooms(root, rooms);
            return rooms;
        }

        /// <summary>BSP 트리 전체를 반환 (복도 연결용)</summary>
        public static BSPNode GenerateTree(int width, int height, int depth,
            int minRoomSize, int maxRoomSize, float roomPadding, System.Random rng)
        {
            var root = new BSPNode { Rect = new RectInt(0, 0, width, height) };
            Split(root, depth, minRoomSize, rng);
            CreateRooms(root, minRoomSize, maxRoomSize, roomPadding, rng);
            return root;
        }

        private static void Split(BSPNode node, int depth, int minSize, System.Random rng)
        {
            if (depth <= 0) return;
            if (node.Rect.width < minSize * 2 && node.Rect.height < minSize * 2) return;

            // 가로/세로 분할 결정
            bool vertical;
            if (node.Rect.width > node.Rect.height * 1.25f) vertical = true;
            else if (node.Rect.height > node.Rect.width * 1.25f) vertical = false;
            else vertical = rng.NextDouble() > 0.5;

            if (vertical)
            {
                if (node.Rect.width < minSize * 2) return;
                var split = minSize + rng.Next(node.Rect.width - minSize * 2 + 1);
                node.Left = new BSPNode { Rect = new RectInt(node.Rect.x, node.Rect.y, split, node.Rect.height) };
                node.Right = new BSPNode { Rect = new RectInt(node.Rect.x + split, node.Rect.y, node.Rect.width - split, node.Rect.height) };
            }
            else
            {
                if (node.Rect.height < minSize * 2) return;
                var split = minSize + rng.Next(node.Rect.height - minSize * 2 + 1);
                node.Left = new BSPNode { Rect = new RectInt(node.Rect.x, node.Rect.y, node.Rect.width, split) };
                node.Right = new BSPNode { Rect = new RectInt(node.Rect.x, node.Rect.y + split, node.Rect.width, node.Rect.height - split) };
            }

            Split(node.Left, depth - 1, minSize, rng);
            Split(node.Right, depth - 1, minSize, rng);
        }

        private static void CreateRooms(BSPNode node, int minSize, int maxSize, float padding, System.Random rng)
        {
            if (node.IsLeaf)
            {
                var w = Mathf.Clamp(Mathf.RoundToInt(node.Rect.width * padding), minSize, maxSize);
                var h = Mathf.Clamp(Mathf.RoundToInt(node.Rect.height * padding), minSize, maxSize);
                w = Mathf.Min(w, node.Rect.width - 2);
                h = Mathf.Min(h, node.Rect.height - 2);
                if (w < minSize || h < minSize) return;

                var x = node.Rect.x + 1 + rng.Next(Mathf.Max(1, node.Rect.width - w - 2));
                var y = node.Rect.y + 1 + rng.Next(Mathf.Max(1, node.Rect.height - h - 2));

                node.Room = new RectInt(x, y, w, h);
            }
            else
            {
                if (node.Left != null) CreateRooms(node.Left, minSize, maxSize, padding, rng);
                if (node.Right != null) CreateRooms(node.Right, minSize, maxSize, padding, rng);
            }
        }

        private static void CollectRooms(BSPNode node, List<RectInt> rooms)
        {
            if (node == null) return;
            if (node.Room.HasValue) rooms.Add(node.Room.Value);
            CollectRooms(node.Left, rooms);
            CollectRooms(node.Right, rooms);
        }

        /// <summary>BSP 트리에서 형제 방 쌍 추출 (복도 연결용)</summary>
        public static List<(RectInt, RectInt)> GetSiblingPairs(BSPNode node)
        {
            var pairs = new List<(RectInt, RectInt)>();
            CollectSiblingPairs(node, pairs);
            return pairs;
        }

        private static RectInt? GetRoomFromNode(BSPNode node)
        {
            if (node == null) return null;
            if (node.Room.HasValue) return node.Room;
            return GetRoomFromNode(node.Left) ?? GetRoomFromNode(node.Right);
        }

        private static void CollectSiblingPairs(BSPNode node, List<(RectInt, RectInt)> pairs)
        {
            if (node == null || node.IsLeaf) return;

            var leftRoom = GetRoomFromNode(node.Left);
            var rightRoom = GetRoomFromNode(node.Right);

            if (leftRoom.HasValue && rightRoom.HasValue)
                pairs.Add((leftRoom.Value, rightRoom.Value));

            CollectSiblingPairs(node.Left, pairs);
            CollectSiblingPairs(node.Right, pairs);
        }
    }
}
