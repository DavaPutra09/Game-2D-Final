using System.Collections.Generic;
using UnityEngine;

namespace JungleMathGame.Quiz
{
    public struct MathQuestion
    {
        public string Prompt;
        public int CorrectAnswer;
        public int[] Options;
    }

    /// <summary>
    /// Generates randomized arithmetic problems (+, -, x, /) with exact integer division
    /// and 4 distinct multiple-choice answers.
    /// </summary>
    public static class MathQuestionGenerator
    {
        private enum Operation
        {
            Add = 0,
            Subtract = 1,
            Multiply = 2,
            Divide = 3
        }

        public static MathQuestion Generate()
        {
            Operation op = (Operation)Random.Range(0, 4);
            int a;
            int b;
            int answer;
            string symbol;

            switch (op)
            {
                case Operation.Add:
                    a = Random.Range(3, 26);
                    b = Random.Range(2, 26);
                    answer = a + b;
                    symbol = "+";
                    break;

                case Operation.Subtract:
                    a = Random.Range(10, 40);
                    b = Random.Range(2, a);
                    answer = a - b;
                    symbol = "-";
                    break;

                case Operation.Multiply:
                    a = Random.Range(2, 13);
                    b = Random.Range(2, 13);
                    answer = a * b;
                    symbol = "×";
                    break;

                default:
                    // Guarantee exact integer division: a = b * answer
                    b = Random.Range(2, 11);
                    answer = Random.Range(2, 13);
                    a = b * answer;
                    symbol = "÷";
                    break;
            }

            string prompt = $"{a} {symbol} {b} = ?";
            int[] options = BuildOptions(answer);

            return new MathQuestion
            {
                Prompt = prompt,
                CorrectAnswer = answer,
                Options = options
            };
        }

        private static int[] BuildOptions(int correct)
        {
            HashSet<int> used = new HashSet<int> { correct };
            List<int> choices = new List<int>(4) { correct };

            int attempts = 0;
            while (choices.Count < 4 && attempts < 50)
            {
                attempts++;
                int offset = Random.Range(-6, 7);
                if (offset == 0)
                {
                    offset = Random.value < 0.5f ? 1 : -1;
                }

                int candidate = Mathf.Max(0, correct + offset);
                if (used.Add(candidate))
                {
                    choices.Add(candidate);
                }
            }

            int fallback = 1;
            while (choices.Count < 4)
            {
                int candidate = correct + fallback;
                if (used.Add(candidate))
                {
                    choices.Add(candidate);
                }
                fallback++;
            }

            // Fisher-Yates shuffle
            for (int i = choices.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (choices[i], choices[j]) = (choices[j], choices[i]);
            }

            return choices.ToArray();
        }
    }
}
